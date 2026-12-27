using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;
using Microsoft.EntityFrameworkCore;
using Notification.Domain.Entities;
using Notification.Infrastructure.Persistence;
using Npgsql;

namespace Notification.Infrastructure.Messaging;

public sealed partial class BroadcastDeliverySender(NotificationDbContext db, string publicUrl, BroadcastLinkCodec linksCodec)
{
    public async Task SendAsync(long broadcastId, int position, long? chatId, string content,
        Func<string, Task<long?>> send, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(broadcastId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(position);

        var delivery = await db.BroadcastDeliveries.SingleOrDefaultAsync(
            d => d.BroadcastId == broadcastId && d.Position == position, cancellationToken);
        if (delivery == null)
        {
            delivery = new BroadcastDelivery { BroadcastId = broadcastId, Position = position, ChatId = chatId };
            db.BroadcastDeliveries.Add(delivery);
        }
        else
        {
            if (delivery.Status == "sent" ||
                delivery.Status == "sending" && delivery.AttemptAt > DateTime.UtcNow.AddMinutes(-10))
                return;
            delivery.Status = "sending";
            delivery.AttemptAt = DateTime.UtcNow;
        }

        var origin = Uri.TryCreate(publicUrl, UriKind.Absolute, out var uri) &&
                     uri.Scheme is "https" or "http" && uri.Query == "" && uri.Fragment == ""
            ? uri : null;
        // A mail proxy can request the image before SMTP disconnects. Publish eligibility with the ID.
        delivery.WebTracking = delivery.ChatId == null && origin != null;
        delivery.Links = [];
        try
        {
            // Reserve one slot per recipient before contacting the provider, including on Kafka replay.
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException) { return; }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return;
        }

        try
        {
            // The database assigns the delivery ID when the slot is reserved.
            var rendered = origin == null ? content : Decorate(delivery, content, origin);
            delivery.MessageId = await send(rendered);
            delivery.SentAt = DateTime.UtcNow;
            delivery.Status = "sent";
        }
        catch
        {
            delivery.Status = "failed";
            await db.SaveChangesAsync(CancellationToken.None);
            throw;
        }
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private string Decorate(BroadcastDelivery delivery, string content, Uri origin)
    {
        var root = $"{origin.AbsoluteUri.TrimEnd('/')}/b/{linksCodec.Encode(delivery.Id)}";
        var links = new Dictionary<string, int>(StringComparer.Ordinal);
        string Track(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var target) ||
                target.Scheme is not ("https" or "http") || target.UserInfo.Length > 0 ||
                url.Any(char.IsControl)) return url;
            if (!links.TryGetValue(target.AbsoluteUri, out var index))
            {
                index = links.Count;
                links.Add(target.AbsoluteUri, index);
            }
            return $"{root}/c/{index}";
        }

        string result;
        if (delivery.ChatId != null)
        {
            result = TelegramLink().Replace(content, match =>
            {
                var url = match.Value.TrimEnd('.', ',', ';', '!', '?', ':', ']', '}');
                if (url.EndsWith(')') && url.Count(c => c == ')') > url.Count(c => c == '('))
                    url = url[..^1];
                return Track(url) + match.Value[url.Length..];
            });
            if (result.Length > 4096) return content;
        }
        else
        {
            var html = new HtmlDocument();
            html.LoadHtml(content);
            foreach (var anchor in html.DocumentNode.Descendants("a"))
            {
                if (anchor.Attributes["href"] is not { } href) continue;
                var url = WebUtility.HtmlDecode(href.Value).Trim();
                var tracked = Track(url);
                if (tracked != url) href.Value = tracked;
            }
            var body = html.DocumentNode.Descendants("body").FirstOrDefault() ?? html.DocumentNode;
            body.AppendChild(HtmlNode.CreateNode($"""
                <div style="text-align:center;padding:16px;font:13px Arial,sans-serif;color:#64748b">
                  <a href="{root}/feedback">Gửi phản hồi</a> · Bản tin ghi nhận lượt mở và nhấp liên kết.
                  <img src="{root}/open.gif" width="1" height="1" alt="">
                </div>
                """));
            result = html.DocumentNode.OuterHtml;
        }
        delivery.WebTracking = true;
        delivery.Links = links.Keys.ToArray();
        return result;
    }

    [GeneratedRegex("""\bhttps?://[^\s<>"']+""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TelegramLink();
}
