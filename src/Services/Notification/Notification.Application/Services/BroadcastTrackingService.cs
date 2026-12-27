using Contracts.Protos.Notification;
using Microsoft.EntityFrameworkCore;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Npgsql;

namespace Notification.Application.Services;

public sealed class BroadcastTrackingService(NotificationDbContext db)
{
    private IQueryable<BroadcastDelivery> WebDeliveries =>
        db.BroadcastDeliveries.AsNoTracking().Where(d => d.WebTracking && d.Status == "sent");

    public async Task OpenAsync(long deliveryId, CancellationToken ct)
    {
        if (await db.BroadcastDeliveries.AnyAsync(d => d.Id == deliveryId && d.ChatId == null &&
                d.WebTracking && (d.Status == "sending" || d.Status == "sent"), ct))
        {
            db.BroadcastInteractions.Add(new BroadcastInteraction { DeliveryId = deliveryId, Kind = "open" });
            await db.SaveChangesAsync(ct);
        }
    }

    public async Task<string?> ClickAsync(long deliveryId, int index, CancellationToken ct)
    {
        if (index < 0) return null;
        var links = await WebDeliveries.Where(d => d.Id == deliveryId).Select(d => d.Links)
            .SingleOrDefaultAsync(ct);
        if (links == null || index >= links.Length ||
            !Uri.TryCreate(links[index], UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https")) return null;
        db.BroadcastInteractions.Add(new BroadcastInteraction { DeliveryId = deliveryId, Kind = "click", Link = index });
        await db.SaveChangesAsync(ct);
        return uri.AbsoluteUri;
    }

    public Task<bool> CanRateAsync(long deliveryId, CancellationToken ct) =>
        WebDeliveries.AnyAsync(d => d.Id == deliveryId && d.ChatId == null, ct);

    public async Task<bool> RateAsync(long deliveryId, int rating, string? feedback, CancellationToken ct)
    {
        if (rating is < 1 or > 5 || !await CanRateAsync(deliveryId, ct)) return false;
        await RecordReplyAsync(deliveryId, 0, rating, feedback, ct);
        return true;
    }

    public async Task ReplyAsync(long chatId, long originalId, long replyId, string? text, CancellationToken ct)
    {
        var deliveryId = await db.BroadcastDeliveries.Where(d =>
                d.ChatId == chatId && d.MessageId == originalId && d.Status == "sent")
            .Select(d => d.Id).SingleOrDefaultAsync(ct);
        if (deliveryId > 0) await RecordReplyAsync(deliveryId, replyId, null, text, ct);
    }

    private async Task RecordReplyAsync(long deliveryId, long replyId, int? rating, string? text, CancellationToken ct)
    {
        if (await db.BroadcastInteractions.AnyAsync(i => i.DeliveryId == deliveryId && i.ReplyId == replyId, ct))
            return;
        var comment = text?.Replace("\0", "").Trim();
        if (comment?.Length > 1000) comment = comment[..(char.IsHighSurrogate(comment[999]) ? 999 : 1000)];
        var reply = new BroadcastInteraction
        {
            DeliveryId = deliveryId,
            Kind = "reply",
            ReplyId = replyId,
            Rating = rating,
            Feedback = comment
        };
        db.BroadcastInteractions.Add(reply);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Concurrent form submissions or Telegram retries represent the same reply.
            db.Entry(reply).State = EntityState.Detached;
        }
    }

    public async Task<BroadcastTrackingReport> GetAsync(long broadcastId, CancellationToken ct)
    {
        var report = new BroadcastTrackingReport();
        var deliveries = await db.BroadcastDeliveries.AsNoTracking()
            .Where(d => d.BroadcastId == broadcastId).OrderBy(d => d.Position).ToListAsync(ct);
        if (deliveries.Count == 0) return report;

        // A retry reuses the same ID. Only include events from the successful attempt.
        var deliveryIds = deliveries.Where(d => d.Status == "sent").Select(d => d.Id).ToArray();
        var events = from i in db.BroadcastInteractions.AsNoTracking()
                     join d in db.BroadcastDeliveries on i.DeliveryId equals d.Id
                     where deliveryIds.Contains(i.DeliveryId) && i.At >= d.AttemptAt
                     select i;
        // Use the same Vietnam calendar day for every viewer, independent of browser time zone.
        var days = await events.GroupBy(i => i.At.AddHours(7).Date)
            .Select(g => new
            {
                Date = g.Key,
                Opens = g.Count(i => i.Kind == "open"),
                Clicks = g.Count(i => i.Kind == "click"),
                Replies = g.Count(i => i.Kind == "reply")
            }).OrderByDescending(day => day.Date).ToListAsync(ct);
        report.Days.AddRange(days.Select(day => new BroadcastActivityDay
        {
            Date = day.Date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            Opens = day.Opens,
            Clicks = day.Clicks,
            Replies = day.Replies
        }));
        var counts = await events.GroupBy(i => new { i.DeliveryId, i.Kind, i.Link })
            .Select(g => new
            {
                g.Key.DeliveryId,
                g.Key.Kind,
                g.Key.Link,
                Count = g.Count(),
                First = g.Min(i => i.At),
                Last = g.Max(i => i.At)
            }).ToListAsync(ct);
        var byRecipient = counts.ToLookup(i => i.DeliveryId);
        var latestReplies = await events.Where(i => i.Kind == "reply")
            .GroupBy(i => i.DeliveryId)
            .Select(g => g.OrderByDescending(i => i.At).ThenByDescending(i => i.Id).First())
            .ToDictionaryAsync(i => i.DeliveryId, ct);
        var links = new Dictionary<string, TrackedLink>(StringComparer.Ordinal);

        foreach (var delivery in deliveries)
        {
            var activity = byRecipient[delivery.Id];
            var opened = activity.SingleOrDefault(i => i.Kind == "open");
            var clicks = activity.Where(i => i.Kind == "click").ToDictionary(i => i.Link!.Value);
            var replies = activity.SingleOrDefault(i => i.Kind == "reply");
            latestReplies.TryGetValue(delivery.Id, out var latest);
            report.Recipients.Add(new TrackedRecipient
            {
                Position = delivery.Position,
                Status = delivery.Status,
                WebTracking = delivery.WebTracking,
                SentAt = Format(delivery.SentAt),
                Opens = opened?.Count ?? 0,
                Clicks = clicks.Values.Sum(i => i.Count),
                Replies = replies?.Count ?? 0,
                Rating = latest?.Rating ?? 0,
                Feedback = latest?.Feedback ?? "",
                FirstOpen = Format(opened?.First),
                FirstClick = Format(clicks.Values.Min(i => (DateTime?)i.First)),
                LastReply = Format(replies?.Last),
                LastActivity = Format(activity.Max(i => (DateTime?)i.Last))
            });

            if (delivery.Status != "sent") continue;
            for (var index = 0; index < delivery.Links.Length; index++)
            {
                var url = delivery.Links[index];
                if (!links.TryGetValue(url, out var link))
                    links[url] = link = new TrackedLink { Url = url };
                link.Recipients++;
                if (!clicks.TryGetValue(index, out var click)) continue;
                link.Visitors++;
                link.Clicks += click.Count;
            }
        }
        report.Links.AddRange(links.Values.OrderByDescending(l => l.Clicks).ThenBy(l => l.Url));
        return report;
    }

    private static string Format(DateTime? value) => value?.ToString("O") ?? "";
}
