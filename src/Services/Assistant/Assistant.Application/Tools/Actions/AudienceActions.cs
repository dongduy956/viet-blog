using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Contracts.Protos.Jobs;
using Contracts.Protos.Notification;
using Google.Protobuf.WellKnownTypes;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record StopSubscriptions(string Channel, long[] Ids);

public sealed record DeleteSubscriptions(string Channel, long[] Ids);

/// <param name="Recipients">Null sends to everybody who is subscribed at the moment of confirming.</param>
public sealed record SendBroadcast(string Channel, string Subject, string Content, Subscriber[]? Recipients, DateTimeOffset? At);

public sealed record DeleteBroadcasts(string[] Ids);

public sealed record Subscriber(long Id, string Address, string Name);

[McpServerToolType]
public sealed class AudienceActions(
    NotificationGrpcService.NotificationGrpcServiceClient notifications,
    JobGrpcService.JobGrpcServiceClient jobs,
    TimeProvider time,
    ToolContext context)
    : IActionHandler<StopSubscriptions>, IActionHandler<DeleteSubscriptions>, IActionHandler<SendBroadcast>, IActionHandler<DeleteBroadcasts>
{
    private const int PageSize = 100;
    // The limits of the Jobs service for one broadcast.
    private const int MaxRecipients = 500;
    private const int MaxTelegramLength = 4096;
    private static readonly string[] Placeholders = ["{{", "{%"];
    private const string ChannelDescription = "newsletter = e-mail, or telegram";
    private const string WhoDescription = "E-mail addresses for newsletter, names or usernames for telegram";

    [McpServerTool(Name = "admin_subscribers_stop", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 4)]
    [Description("Stops sending the newsletter or Telegram messages to subscribers but keeps them in the list. Use when staff ask for it: \"ngừng " +
        "gửi bản tin cho ...\", \"hủy đăng ký của ...\", \"tắt nhận tin\".")]
    public async Task<ToolResult<string>> StopAsync(
        [Description(WhoDescription)] string[] subscribers,
        [Description(ChannelDescription)]
        [AllowedValues("newsletter", "telegram")]
        string channel = "newsletter",
        CancellationToken cancellationToken = default)
    {
        var found = (await FindAsync(channel, subscribers, null, cancellationToken)).ToList();
        return Proposal.Of(
            context.Pick($"Ngừng gửi tin cho {Count(found.Count)}", $"Stop sending to {Count(found.Count)}"), Describe(found),
            new StopSubscriptions(channel, found.Select(item => item.Id).ToArray()));
    }

    [McpServerTool(Name = "admin_subscribers_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 8)]
    [Description("Deletes newsletter or Telegram subscribers for good, by name or all who no longer get messages. Use when staff ask for it: " +
        "\"xóa người đăng ký\", \"dọn những người đã hủy đăng ký\".")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description(WhoDescription + ". Leave out together with allInactive.")] string[]? subscribers = null,
        [Description("true for everybody who no longer gets messages")] bool allInactive = false,
        [Description(ChannelDescription)]
        [AllowedValues("newsletter", "telegram")]
        string channel = "newsletter",
        CancellationToken cancellationToken = default)
    {
        var named = subscribers is { Length: > 0 };
        if (named == allInactive) throw new McpException("Give subscribers or set allInactive, not both.");
        var found = named ? await FindAsync(channel, subscribers!, null, cancellationToken)
            : (await ListAsync(channel, string.Empty, false, MaxRecipients, cancellationToken)).Items;
        if (found.Count == 0) throw new McpException("No inactive subscriber was found.");
        return Proposal.Of(
            context.Pick($"Xóa {Count(found.Count)}", $"Delete {Count(found.Count)}"),
            [.. Describe(found), context.Pick("Không khôi phục được.", "This cannot be undone.")],
            new DeleteSubscriptions(channel, found.Select(item => item.Id).ToArray()), dangerous: true);
    }

    [McpServerTool(Name = "admin_broadcasts_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 4)]
    [Description("Sends a message to subscribers by e-mail or Telegram, now or at a set time. Use when staff ask for it: \"gửi bản tin\", \"gửi " +
        "thông báo cho mọi người\", \"hẹn gửi lúc 8 giờ\". Write the text yourself when they only say what it is about. A scheduled message " +
        "can only be cancelled on its page in the admin area, before sending starts.")]
    public async Task<ToolResult<string>> SendAsync(
        [Description("Subject, one line")] string subject,
        [Description("The message as plain text, the same for everybody. Separate paragraphs with an empty line.")] string content,
        [Description("newsletter = send by e-mail, or telegram")]
        [AllowedValues("newsletter", "telegram")]
        string channel = "newsletter",
        [Description(WhoDescription + ". Leave out to send to everybody subscribed.")] string[]? recipients = null,
        [Description("When to send, yyyy-MM-dd HH:mm in Vietnam time. Leave out to send right away.")] string? sendAt = null,
        CancellationToken cancellationToken = default)
    {
        Check(channel);
        var heading = string.Join(' ', ToolInput.Required(subject, "subject", 500).Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
        var text = ToolInput.Required(content, "content", 20_000);
        if (channel == "telegram" && heading.Length + text.Length + 2 > MaxTelegramLength)
            throw new McpException($"A Telegram message can hold {MaxTelegramLength} characters with its subject. Shorten the text.");
        // The sender would replace them, and leave a gap where it does not know the name.
        if (Placeholders.Any(mark => heading.Contains(mark) || text.Contains(mark)))
            throw new McpException("Placeholders such as {{ name }} are not possible here. Write the message without them. Personal fields need the " +
                "compose page, /admin/broadcasts.");
        var at = Time(sendAt);
        var named = recipients is { Length: > 0 } ? await FindAsync(channel, recipients, true, cancellationToken) : null;
        var all = named ?? await EverybodyAsync(channel, cancellationToken);
        // Tells about a message that cannot be sent now instead of after the person confirmed.
        await ToolCall.RunAsync(jobs.PreviewBroadcastAsync(new BroadcastPreviewRequest
        {
            Channel = ChannelCode(channel), Subject = heading, Content = Body(channel, text), RecipientAddress = all[0].Address,
            RecipientDisplayName = all[0].Name
        }, cancellationToken: cancellationToken));
        return Proposal.Of(
            context.Pick($"Gửi {(channel == "telegram" ? "tin Telegram" : "email")} tới {Count(all.Count)}",
                $"Send {(channel == "telegram" ? "a Telegram message" : "an e-mail")} to {Count(all.Count)}"),
            [
                Proposal.Line(context.Pick("Tiêu đề", "Subject"), heading),
                Proposal.Line(context.Pick("Nội dung", "Message"), text),
                Proposal.Line(context.Pick("Thời gian", "Time"), at is { } moment
                    ? VietnamTime.From(moment).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)
                    : context.Pick("Gửi ngay", "Right away")),
                .. named == null ? [] : Describe(named),
                at == null
                    ? context.Pick("Tin đã gửi thì không thu hồi được.", "A sent message cannot be called back.")
                    : context.Pick("Trước giờ gửi, bạn có thể hủy trong Lịch sử gửi tin.", "Until it is sent, you can cancel it in the broadcast history.")
            ],
            new SendBroadcast(channel, heading, text, named?.ToArray(), at), dangerous: true);
    }

    [McpServerTool(Name = "admin_broadcasts_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission("notifications", 8)]
    [Description("Deletes finished or failed broadcasts from the history. Use when staff ask for it: \"xóa tin đã gửi\", \"bỏ tin ... khỏi lịch sử\", \"xóa bản tin bị lỗi\". It " +
        "cannot stop one that is waiting or being sent.")]
    public async Task<ToolResult<string>> DeleteBroadcastsAsync(
        [Description("Subjects, or ids from admin_broadcasts, 1 to 20")] string[] broadcasts,
        CancellationToken cancellationToken = default)
    {
        if (broadcasts.Length is 0 or > 20) throw new McpException("broadcasts must hold 1 to 20 items.");
        var recent = (await ToolCall.RunAsync(jobs.ListBroadcastsAsync(
            new BroadcastListParams { Limit = PageSize }, cancellationToken: cancellationToken))).Broadcasts;
        var found = broadcasts.Select(text => recent.FirstOrDefault(item => item.Id == text.Trim()) ??
                NameMatch.Newest(recent, text, item => item.Subject, certain: true) ?? throw NameMatch.NotFound("broadcast", text, recent.Select(item => item.Subject), certain: true))
            .DistinctBy(item => item.Id).ToList();
        if (found.FirstOrDefault(item => item.Status is not ("completed" or "failed" or "cancelled")) is { } unfinished)
            throw new McpException($"\"{PersonalData.Redact(unfinished.Subject)}\" is not finished yet. Only completed or failed broadcasts can be deleted, " +
                "and a scheduled one is cancelled on its page in the admin area.");
        return Proposal.Of(
            context.Pick($"Xóa {found.Count} tin khỏi lịch sử gửi", $"Delete {found.Count} {(found.Count == 1 ? "broadcast" : "broadcasts")} from the history"),
            [
                .. found.Select(item => item.CreatedAt is null
                    ? item.Subject
                    : $"{item.Subject} ({VietnamTime.From(item.CreatedAt.ToDateTimeOffset()):dd/MM/yyyy})"),
                context.Pick("Không khôi phục được.", "This cannot be undone.")
            ],
            new DeleteBroadcasts(found.Select(item => item.Id).ToArray()), dangerous: true);
    }

    public async Task<ActionOutcome> RunAsync(StopSubscriptions command, CancellationToken cancellationToken)
    {
        var (done, problem) = await ActionRunner.EachAsync(command.Ids, context.Culture, async id =>
        {
            var subscriber = new SubscriberLookup { Id = id };
            if (command.Channel == "telegram")
                await ToolCall.RunAsync(notifications.DeactivateTelegramSubscriptionAsync(subscriber, cancellationToken: cancellationToken));
            else
                await ToolCall.RunAsync(notifications.DeactivateNewsletterSubscriptionAsync(subscriber, cancellationToken: cancellationToken));
        });
        if (problem != null)
            return new(context.Pick(
                $"Mới ngừng gửi được cho {done}/{command.Ids.Length} người, tính từ người đầu tiên trên thẻ. Người tiếp theo bị lỗi: {problem}",
                $"Stopped only the first {done} of {command.Ids.Length} subscriptions on the card. The next one failed: {problem}"),
                Page(command.Channel), Partial: true);
        return new(context.Pick($"Đã ngừng gửi tin cho {Count(command.Ids.Length)}.", $"Stopped sending to {Count(command.Ids.Length)}."),
            Page(command.Channel));
    }

    public async Task<ActionOutcome> RunAsync(DeleteSubscriptions command, CancellationToken cancellationToken)
    {
        var request = new SubscriptionBatchDeletion { Ids = { command.Ids } };
        var result = await ToolCall.RunAsync(command.Channel == "telegram"
            ? notifications.DeleteTelegramSubscriptionsAsync(request, cancellationToken: cancellationToken)
            : notifications.DeleteNewsletterSubscriptionsAsync(request, cancellationToken: cancellationToken));
        return new(context.Pick($"Đã xóa {Count(result.DeletedCount)}.", $"Deleted {Count(result.DeletedCount)}."), Page(command.Channel));
    }

    public async Task<ActionOutcome> RunAsync(SendBroadcast command, CancellationToken cancellationToken)
    {
        IReadOnlyList<Subscriber> recipients = command.Recipients ?? [.. await EverybodyAsync(command.Channel, cancellationToken)];
        var job = await ToolCall.RunAsync(jobs.CreateBroadcastAsync(new BroadcastCreation
        {
            Channel = ChannelCode(command.Channel),
            Subject = command.Subject,
            Content = Body(command.Channel, command.Content),
            Recipients =
            {
                recipients.Select(item => new BroadcastRecipient { SubscriberId = item.Id, Address = item.Address, DisplayName = item.Name })
            },
            ScheduledAt = command.At?.ToTimestamp()
        }, cancellationToken: cancellationToken));
        return new(
            command.At is { } at
                ? context.Pick($"Đã hẹn gửi tới {Count(recipients.Count)} lúc {VietnamTime.From(at):HH:mm dd/MM/yyyy}.",
                    $"Scheduled for {Count(recipients.Count)} at {VietnamTime.From(at):HH:mm dd/MM/yyyy}.")
                : context.Pick($"Đang gửi tới {Count(recipients.Count)}.", $"Sending to {Count(recipients.Count)}."),
            new ToolReference(command.Subject, $"/admin/broadcasts/{job.Id}", string.Empty));
    }

    public async Task<ActionOutcome> RunAsync(DeleteBroadcasts command, CancellationToken cancellationToken)
    {
        var result = await ToolCall.RunAsync(jobs.DeleteBroadcastsAsync(
            new BroadcastBatchDeletion { Ids = { command.Ids } }, cancellationToken: cancellationToken));
        return new(context.Pick($"Đã xóa {result.DeletedCount} tin.", $"Deleted {result.DeletedCount} {(result.DeletedCount == 1 ? "broadcast" : "broadcasts")}."),
            new ToolReference(context.Pick("Tin đã gửi", "Broadcasts"), "/admin/broadcasts", string.Empty));
    }

    private async Task<List<Subscriber>> EverybodyAsync(string channel, CancellationToken cancellationToken)
    {
        var (items, hasMore) = await ListAsync(channel, string.Empty, true, MaxRecipients, cancellationToken);
        if (hasMore)
            throw new McpException(context.Pick(
                $"Có hơn {MaxRecipients} người đang nhận tin, mỗi lần chỉ gửi được tối đa {MaxRecipients} người. Hãy chọn người nhận ở trang soạn tin.",
                $"More than {MaxRecipients} people are subscribed and one broadcast reaches at most {MaxRecipients}. Choose the recipients on the compose page."));
        return items.Count > 0 ? items : throw new McpException(context.Pick("Chưa có ai đang nhận tin.", "Nobody is subscribed at the moment."));
    }

    private async Task<List<Subscriber>> FindAsync(string channel, string[] names, bool? active, CancellationToken cancellationToken)
    {
        Check(channel);
        if (names.Length is 0 or > 50) throw new McpException("Give 1 to 50 subscribers.");
        var found = new List<Subscriber>();
        foreach (var name in names)
        {
            // The closest names are not listed: they would be addresses of other people.
            found.Add((channel == "newsletter"
                    ? (await ListAsync(channel, name.Trim(), active, PageSize, cancellationToken)).Items
                        .FirstOrDefault(item => string.Equals(item.Address, name.Trim(), StringComparison.OrdinalIgnoreCase))
                    : await TelegramAsync(name.Trim().TrimStart('@'), active, cancellationToken))
                ?? throw new McpException(active == true ? "One of them is not subscribed at the moment." : "One of them is not in the list. " +
                    "Newsletter subscribers need the complete e-mail address."));
        }
        return found.DistinctBy(item => item.Id).ToList();
    }

    // The service looks for the whole text in each field, and first and last name are two fields.
    private async Task<Subscriber?> TelegramAsync(string name, bool? active, CancellationToken cancellationToken)
    {
        foreach (var search in name.Split(' ', StringSplitOptions.RemoveEmptyEntries).OrderByDescending(word => word.Length).Prepend(name).Distinct())
        {
            var request = new SubscriberParams { Search = search, Limit = PageSize };
            if (active is { } wanted) request.IsActive = wanted;
            var people = (await ToolCall.RunAsync(
                notifications.GetTelegramSubscriptionsAsync(request, cancellationToken: cancellationToken))).Subscribers;
            var match = people.FirstOrDefault(item => string.Equals(item.TelegramUsername, name, StringComparison.OrdinalIgnoreCase))
                ?? NameMatch.Certain(people, name, "subscriber", NameOf);
            if (match != null) return ToSubscriber(match);
        }
        return null;
    }

    private static Subscriber ToSubscriber(TelegramSubscriberProfile item) =>
        new(item.Id, item.TelegramUserId.ToString(CultureInfo.InvariantCulture), NameOf(item));

    private async Task<(List<Subscriber> Items, bool HasMore)> ListAsync(
        string channel, string search, bool? active, int max, CancellationToken cancellationToken)
    {
        Check(channel);
        var request = new SubscriberParams { Search = search, Limit = PageSize };
        if (active is { } wanted) request.IsActive = wanted;
        var items = new List<Subscriber>();
        do
        {
            int count;
            if (channel == "telegram")
            {
                var page = await ToolCall.RunAsync(notifications.GetTelegramSubscriptionsAsync(request, cancellationToken: cancellationToken));
                items.AddRange(page.Subscribers.Select(ToSubscriber));
                (count, request.After) = (page.Subscribers.Count, page.After);
            }
            else
            {
                var page = await ToolCall.RunAsync(notifications.GetNewsletterSubscriptionsAsync(request, cancellationToken: cancellationToken));
                items.AddRange(page.Subscribers.Select(item => new Subscriber(item.Id, item.Email, string.Empty)));
                (count, request.After) = (page.Subscribers.Count, page.After);
            }
            if (count == 0) request.After = string.Empty;
        } while (request.After.Length > 0 && items.Count < max);
        return (items.Take(max).ToList(), request.After.Length > 0 || items.Count > max);
    }

    private DateTimeOffset? Time(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTime.TryParseExact(value.Trim(), ["yyyy-MM-dd HH:mm", "yyyy-MM-dd'T'HH:mm", "yyyy-MM-dd'T'HH:mm:ss"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            throw new McpException("sendAt must look like 2026-12-31 08:30.");
        var at = VietnamTime.At(local);
        return at > time.GetUtcNow() ? at : throw new McpException("sendAt is already over. Ask the person for a later time.");
    }

    private static void Check(string channel) => ToolInput.OneOf(channel, "channel", "newsletter", "telegram");

    private static string ChannelCode(string channel) => channel == "telegram" ? "telegram" : "email";

    /// <summary>E-mails are HTML. The person writes plain text, so HTML characters are shown as typed.</summary>
    private static string Body(string channel, string text)
    {
        if (channel == "telegram") return text;
        var paragraphs = text.Replace("\r\n", "\n").Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(paragraph => paragraph.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\n", "<br>"))
            .Select(paragraph => $"<p style=\"margin:0 0 16px;font-size:15px;line-height:1.7\">{paragraph}</p>");
        return "<!doctype html><html><body style=\"margin:0;background:#f8fafc;font-family:Arial,Helvetica,sans-serif;color:#0f172a\">" +
            "<div style=\"max-width:600px;margin:24px auto;padding:24px;background:#ffffff;border:1px solid #e2e8f0;border-radius:16px\">" +
            string.Concat(paragraphs) + "</div></body></html>";
    }

    private static string NameOf(TelegramSubscriberProfile item) =>
        $"{item.FirstName} {item.LastName}".Trim() is { Length: > 0 } name ? name
            : item.UserName.Length > 0 ? item.UserName : item.TelegramUsername;

    private List<string> Describe(List<Subscriber> subscribers) => Proposal.Some(
        subscribers, item => item.Name.Length > 0 ? item.Name : item.Address, left => context.Pick($"và {left} người khác", $"and {left} more"));

    private string Count(long count) => ToolText.Count(count, "người", count == 1 ? "person" : "people", context.Culture);

    private ToolReference Page(string channel) => new(context.Pick("Người đăng ký", "Subscribers"), $"/admin/{channel}-subscriptions", string.Empty);
}
