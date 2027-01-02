using System.Text.Json;
using Contracts.Common;
using Contracts.Events;
using Notification.Infrastructure.Configurations;
using Notification.Infrastructure.Persistence;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MimeKit;

namespace Notification.Infrastructure.Messaging;

public interface ISmtpMailSender
{
    Task SendAsync(byte[] message, CancellationToken cancellationToken = default);
}

public sealed class SmtpMailSender(
    IServiceScopeFactory scopeFactory,
    IOptions<SmtpOptions> smtpOptions,
    ILiquidMailTemplateRenderer templateRenderer,
    ISiteSettingsReader siteSettings,
    NewsletterLinks newsletterLinks,
    ILogger<SmtpMailSender> logger) : ISmtpMailSender
{
    public async Task SendAsync(byte[] message, CancellationToken cancellationToken = default)
    {
        var mailEvent = JsonSerializer.Deserialize<MailEvent>(message)
            ?? throw new InvalidOperationException("Invalid mail event payload.");
        var siteName = (await siteSettings.GetAsync(cancellationToken)).Name;

        string subject;
        string htmlBody;
        string? textBody;
        switch (mailEvent.Action)
        {
            case MailEventActions.ResetPassword:
            {
                var data = RequireData<ResetPasswordMailData>(mailEvent);
                subject = $"Đặt lại mật khẩu {siteName}";
                var model = new
                {
                    siteName,
                    user = new { fullName = mailEvent.RecipientName },
                    otp = data.ResetCode,
                    resetUrl = data.ResetUrl,
                    expiredMinutes = data.ExpiresInMinutes,
                    expiresAtUtc = data.ExpiresAtUtc
                };
                htmlBody = await templateRenderer.RenderAsync("reset-password", model);
                textBody = $"Mã đặt lại mật khẩu: {data.ResetCode}. " +
                    $"Mã hết hạn sau {data.ExpiresInMinutes} phút. Link: {data.ResetUrl}";
                break;
            }
            case MailEventActions.LoginOtp:
            {
                var data = RequireData<LoginOtpMailData>(mailEvent);
                subject = $"Mã đăng nhập {siteName}";
                var model = new
                {
                    siteName,
                    user = new { fullName = mailEvent.RecipientName },
                    otp = data.OtpCode,
                    expiredMinutes = data.ExpiresInMinutes,
                    expiresAtUtc = data.ExpiresAtUtc
                };
                htmlBody = await templateRenderer.RenderAsync("login-otp", model);
                textBody = $"Mã đăng nhập: {data.OtpCode}. " +
                    $"Mã hết hạn sau {data.ExpiresInMinutes} phút.";
                break;
            }
            case MailEventActions.ConfirmEmail:
            {
                var data = RequireData<ConfirmEmailMailData>(mailEvent);
                subject = "Xác nhận địa chỉ email";
                htmlBody = await templateRenderer.RenderAsync("confirm-email", new
                {
                    user = new { fullName = mailEvent.RecipientName },
                    confirmUrl = data.ConfirmUrl,
                    expiredHours = data.ExpiresInHours
                });
                textBody = $"Xác nhận địa chỉ email của bạn: {data.ConfirmUrl}. Liên kết hết hạn sau {data.ExpiresInHours} giờ.";
                break;
            }
            case MailEventActions.ConfirmNewsletter:
            {
                var data = RequireData<ConfirmNewsletterMailData>(mailEvent);
                subject = "Xác nhận đăng ký bản tin";
                htmlBody = await templateRenderer.RenderAsync("confirm-newsletter", new { confirmUrl = data.ConfirmUrl });
                textBody = $"Xác nhận đăng ký nhận bản tin: {data.ConfirmUrl}. Nếu bạn không đăng ký, hãy bỏ qua email này.";
                break;
            }
            case MailEventActions.Broadcast:
            {
                var data = RequireData<BroadcastMailData>(mailEvent);
                ValidateBroadcast(data);
                await using var scope = scopeFactory.CreateAsyncScope();
                var address = mailEvent.RecipientEmail.Trim().ToLowerInvariant();
                // Checked when the mail leaves: the list of a scheduled broadcast can be weeks old.
                if (await scope.ServiceProvider.GetRequiredService<NotificationDbContext>().NewsletterSubscriptions
                        .AnyAsync(row => row.Email == address && !row.IsActive, cancellationToken))
                {
                    logger.LogInformation(
                        "Recipient {Position} of broadcast {BroadcastId} has unsubscribed", data.Position, data.BroadcastId);
                    return;
                }
                var sender = scope.ServiceProvider.GetRequiredService<BroadcastDeliverySender>();
                await sender.SendAsync(data.BroadcastId, data.Position, null, data.HtmlContent, async html =>
                {
                    var unsubscribeUrl = newsletterLinks.UnsubscribeUrl(address);
                    var text = string.IsNullOrWhiteSpace(data.TextContent)
                        ? null
                        : $"{data.TextContent}\n\nHủy nhận bản tin: {unsubscribeUrl}";
                    await SendMailAsync(mailEvent, siteName, data.Subject, WithUnsubscribeLink(html, unsubscribeUrl), text,
                        cancellationToken, newsletterLinks.OneClickUnsubscribeUrl(address));
                    return null;
                }, cancellationToken);
                return;
            }
            default:
                logger.LogWarning(
                    "Unsupported mail action {Action} for event {EventId}",
                    mailEvent.Action,
                    mailEvent.EventId);
                return;
        }

        await SendMailAsync(mailEvent, siteName, subject, htmlBody, textBody, cancellationToken);
    }

    private async Task SendMailAsync(MailEvent mailEvent, string siteName, string subject, string htmlBody,
        string? textBody, CancellationToken cancellationToken, string? unsubscribeUrl = null)
    {
        var email = new MimeMessage();
        if (unsubscribeUrl != null)
        {
            email.Headers.Add(HeaderId.ListUnsubscribe, $"<{unsubscribeUrl}>");
            email.Headers.Add(HeaderId.ListUnsubscribePost, "List-Unsubscribe=One-Click");
        }
        email.To.Add(MailboxAddress.Parse(mailEvent.RecipientEmail));
        email.Subject = subject;
        email.Body = new BodyBuilder
        {
            HtmlBody = htmlBody,
            TextBody = textBody
        }.ToMessageBody();

        var options = smtpOptions.Value;
        var fromName = string.IsNullOrWhiteSpace(options.FromName) ? siteName : options.FromName;
        email.From.Add(new MailboxAddress(fromName, options.FromEmail));

        using var client = new SmtpClient();
        var socketOptions = options.UseSsl
            ? SecureSocketOptions.SslOnConnect
            : SecureSocketOptions.StartTlsWhenAvailable;
        await client.ConnectAsync(options.Host, options.Port, socketOptions, cancellationToken);
        if (!string.IsNullOrWhiteSpace(options.Username))
            await client.AuthenticateAsync(options.Username, options.Password, cancellationToken);
        await client.SendAsync(email, cancellationToken);
        // SMTP has already accepted the message even if closing the connection fails.
        try { await client.DisconnectAsync(true, cancellationToken); }
        catch (Exception ex) { logger.LogDebug(ex, "SMTP disconnect failed after send"); }
    }

    internal static string WithUnsubscribeLink(string html, string url)
    {
        var footer = "<div style=\"text-align:center;padding:0 16px 24px;font:13px Arial,sans-serif;color:#64748b\">" +
            $"<a href=\"{System.Net.WebUtility.HtmlEncode(url)}\" style=\"color:#64748b\">Hủy nhận bản tin</a></div>";
        var end = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? html + footer : html.Insert(end, footer);
    }

    private static TData RequireData<TData>(MailEvent mailEvent)
        where TData : MailEventData
        => mailEvent.Data as TData
            ?? throw new InvalidOperationException(
                $"Mail action '{mailEvent.Action}' requires payload '{typeof(TData).Name}'.");

    private static void ValidateBroadcast(BroadcastMailData data)
    {
        if (string.IsNullOrWhiteSpace(data.Subject) || data.Subject.Length > 998 ||
            data.Subject.Contains('\r') || data.Subject.Contains('\n'))
            throw new InvalidOperationException("Invalid broadcast mail subject.");
        if (string.IsNullOrWhiteSpace(data.HtmlContent))
            throw new InvalidOperationException("Invalid broadcast mail HTML content.");
    }
}
