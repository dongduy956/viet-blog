using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Contracts.Protos.Jobs;
using Contracts.Protos.Notification;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Admin;

public sealed record SubscriberItem(bool Active, string SubscribedAt, string UnsubscribedAt, bool? LinkedToAccount, string Language);

public sealed record BroadcastItem(
    string Id, string Subject, string Channel, string Status, int Recipients, int Delivered, int Failed, string RequestedBy,
    string CreatedAt, string ScheduledAt, string CompletedAt);

public sealed record BroadcastReport(
    BroadcastItem Broadcast, string Content, string Error, int TrackedRecipients, int Opened, int Clicked, int Replied,
    double? AverageRating, int Ratings, IReadOnlyList<BroadcastLink> Links, IReadOnlyList<string> Feedback);

public sealed record BroadcastLink(string Url, int Visitors, int Clicks);

[McpServerToolType]
public sealed class AudienceTools(
    NotificationGrpcService.NotificationGrpcServiceClient notifications,
    JobGrpcService.JobGrpcServiceClient jobs,
    ToolContext context)
{
    private const int MaxFeedback = 10;

    [McpServerTool(Name = "admin_subscribers", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 1)]
    [Description("Latest newsletter or Telegram subscriptions with their dates and state, without saying who they are. Use for \"when did the " +
        "last person subscribe\" (\"người đăng ký nhận tin gần nhất\"). For the number of subscribers use admin_dashboard with area subscribers, " +
        "for a trend use admin_report.")]
    public async Task<ToolResult<SubscriberItem>> SubscribersAsync(
        [Description("newsletter = e-mail, or telegram")]
        [AllowedValues("newsletter", "telegram")]
        string channel = "newsletter",
        [Description("any, active or inactive = no longer subscribed")]
        [AllowedValues("any", "active", "inactive")]
        string state = "any",
        [Description("Subscribed on or after this day, yyyy-MM-dd")] string? from = null,
        [Description("Subscribed on or before this day, yyyy-MM-dd")] string? to = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(channel, "channel", "newsletter", "telegram");
        ToolInput.OneOf(state, "state", "any", "active", "inactive");
        var request = new SubscriberParams
        {
            SubscribedAtFrom = ToolInput.From(from),
            SubscribedAtTo = ToolInput.To(to),
            Limit = ToolInput.Limit(limit)
        };
        if (state != "any") request.IsActive = state == "active";
        List<SubscriberItem> items;
        bool hasMore;
        if (channel == "newsletter")
        {
            var catalog = await ToolCall.RunAsync(notifications.GetNewsletterSubscriptionsAsync(request, cancellationToken: cancellationToken));
            hasMore = catalog.After.Length > 0;
            items = catalog.Subscribers.Select(item => new SubscriberItem(
                item.IsActive, VietnamTime.Text(item.SubscribedAt), VietnamTime.Text(item.UnsubscribedAt), null, string.Empty)).ToList();
        }
        else
        {
            var catalog = await ToolCall.RunAsync(notifications.GetTelegramSubscriptionsAsync(request, cancellationToken: cancellationToken));
            hasMore = catalog.After.Length > 0;
            items = catalog.Subscribers.Select(item => new SubscriberItem(
                item.IsActive, VietnamTime.Text(item.SubscribedAt), VietnamTime.Text(item.UnsubscribedAt), item.UserId > 0, item.LanguageCode)).ToList();
        }
        return new(items, [new ToolReference(ToolText.Pick("Người đăng ký", "Subscribers", context.Culture),
            $"/admin/{channel}-subscriptions", string.Empty)])
        {
            Note = $"{ContentTools.More(hasMore)} Who the subscribers are is only shown on the subscribers page.".Trim()
        };
    }

    [McpServerTool(Name = "admin_broadcasts", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 1)]
    [Description("Lists messages sent or scheduled to subscribers by e-mail or Telegram, newest first, with status and numbers delivered and " +
        "failed. Use for \"latest broadcast\" (\"thông báo gần nhất\", \"bản tin đã gửi\") and \"which one failed\" (\"gửi lỗi\").")]
    public async Task<ToolResult<BroadcastItem>> BroadcastsAsync(
        [Description("any, pending = waiting, processing = being sent, completed or failed")]
        [AllowedValues("any", "pending", "processing", "completed", "failed", "cancelled")]
        string status = "any",
        [Description("true for scheduled messages only (\"hẹn giờ\")")] bool scheduledOnly = false,
        [Description("Created on or after this day, yyyy-MM-dd")] string? from = null,
        [Description("Created on or before this day, yyyy-MM-dd")] string? to = null,
        [Description(ToolInput.LimitDescription)] int limit = 10,
        CancellationToken cancellationToken = default)
    {
        ToolInput.OneOf(status, "status", "any", "pending", "processing", "completed", "failed", "cancelled");
        var request = new BroadcastListParams
        {
            Status = status == "any" ? string.Empty : status,
            CreatedAtFrom = ToolInput.From(from),
            CreatedAtTo = ToolInput.To(to),
            Limit = ToolInput.Limit(limit)
        };
        if (scheduledOnly) request.IsScheduled = true;
        var catalog = await ToolCall.RunAsync(jobs.ListBroadcastsAsync(request, cancellationToken: cancellationToken));
        var items = catalog.Broadcasts.Select(ToItem).ToList();
        return new(items, items.Select(ToReference).ToList())
        {
            Note = $"{ContentTools.More(catalog.After.Length > 0)} Finished broadcasts are removed by the nightly clean-up, so older ones may be missing here.".Trim()
        };
    }

    [McpServerTool(Name = "admin_broadcast_detail", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 1)]
    [Description("Results of one broadcast: how many people opened it, clicked, replied, ratings, feedback and the most clicked links. Use for " +
        "\"how did the last newsletter do\" (\"bản tin vừa rồi bao nhiêu người mở\", \"tỷ lệ mở\", \"phản hồi\").")]
    public async Task<ToolResult<BroadcastReport>> BroadcastAsync(
        [Description("Subject or id of the broadcast. Leave out for the most recent one.")] string? broadcast = null,
        CancellationToken cancellationToken = default)
    {
        var recent = (await ToolCall.RunAsync(jobs.ListBroadcastsAsync(
            new BroadcastListParams { Limit = string.IsNullOrWhiteSpace(broadcast) ? 1 : 100 }, cancellationToken: cancellationToken))).Broadcasts;
        if (recent.Count == 0) throw new McpException("There is no broadcast to show.");
        var match = string.IsNullOrWhiteSpace(broadcast) ? recent[0]
            : recent.FirstOrDefault(item => item.Id == broadcast.Trim()) ??
                NameMatch.Newest(recent, broadcast, item => PersonalData.Redact(item.Subject)) ??
                throw NameMatch.NotFound("broadcast", broadcast, recent.Select(item => item.Subject));
        var detailCall = ToolCall.RunAsync(jobs.GetBroadcastAsync(new JobLookup { Id = match.Id }, cancellationToken: cancellationToken));
        var tracking = await ToolCall.RunAsync(notifications.GetBroadcastTrackingAsync(
            new BroadcastTrackingLookup { Id = match.Id }, cancellationToken: cancellationToken));
        var detail = await detailCall;
        // Recipients have addresses and names, so only numbers about them are returned.
        var rated = tracking.Recipients.Where(recipient => recipient.Rating > 0).ToList();
        var item = ToItem(detail.Broadcast);
        return new([new BroadcastReport(
            item, PersonalData.Redact(PostText.Plain(detail.Content), 2000), PersonalData.Redact(detail.Broadcast.Error, 300),
            tracking.Recipients.Count(recipient => recipient.WebTracking),
            tracking.Recipients.Count(recipient => recipient.Opens > 0),
            tracking.Recipients.Count(recipient => recipient.Clicks > 0),
            tracking.Recipients.Count(recipient => recipient.Replies > 0),
            rated.Count > 0 ? Math.Round(rated.Average(recipient => recipient.Rating), 1) : null, rated.Count,
            tracking.Links.Take(5).Select(link => new BroadcastLink(
                PersonalData.Redact(link.Url.Split('?', '#')[0]), link.Visitors, link.Clicks)).ToList(),
            tracking.Recipients.Where(recipient => recipient.Feedback.Length > 0).Take(MaxFeedback)
                .Select(recipient => PersonalData.Redact(recipient.Feedback, 300)).ToList())], [ToReference(item)])
        {
            Note = "opened, clicked and replied count people, not events. Opens are estimates, because some mail apps load images by themselves."
        };
    }

    private static BroadcastItem ToItem(BroadcastRecord record) => new(
        record.Id, PersonalData.Redact(record.Subject), record.Channel, record.Status, record.RecipientCount, record.Succeeded, record.Failed,
        PersonalData.Redact(record.RequestedByName), VietnamTime.Text(record.CreatedAt), VietnamTime.Text(record.ScheduledAt),
        VietnamTime.Text(record.CompletedAt));

    private ToolReference ToReference(BroadcastItem item) => new(
        item.Subject.Length > 0 ? item.Subject : ToolText.Pick("Tin gửi hàng loạt", "Broadcast", context.Culture), $"/admin/broadcasts/{item.Id}",
        ToolText.Pick($"Đã gửi {item.Delivered}/{item.Recipients}", $"{item.Delivered}/{item.Recipients} delivered", context.Culture));
}
