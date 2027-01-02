using System.Net.Sockets;
using System.Text.Json;
using Contracts.Common;
using Contracts.Events;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Notification.Application.Services;
using Notification.Infrastructure.Persistence;
using Notification.Infrastructure.Configurations;
using Notification.Infrastructure.Messaging;
using MimeKit;

namespace Tests;

[Collection("notification_api")]
public class password_reset_mail_flow_test(host_notification host)
{
    [Fact]
    public async Task liquid_renderer_supports_nested_anonymous_models()
    {
        var renderer = host.GetRequiredService<ILiquidMailTemplateRenderer>();
        var model = new
        {
            user = new { fullName = "Võ Tuấn Kiệt" },
            otp = "123456",
            resetUrl = "https://app.example/reset-password?token=abc",
            expiredMinutes = 10
        };

        var html = await renderer.RenderAsync("reset-password", model);

        Assert.Contains("Võ Tuấn Kiệt", html);
        Assert.Contains("123456", html);
        Assert.Contains("10 phút", html);
        Assert.Contains("https://app.example/reset-password?token=abc", html);
    }

    [Fact]
    public async Task smtp_sender_renders_and_sends_complete_reset_password_email()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = ReceiveMailAsync(host, timeout.Token);
        var sender = host.GetRequiredService<ISmtpMailSender>();
        var mailEvent = CreateMailEvent();

        await sender.SendAsync(JsonSerializer.SerializeToUtf8Bytes(mailEvent), timeout.Token);

        var message = MimeMessage.Load(new MemoryStream(await received));
        Assert.Equal("no-reply@app.local", message.From.Mailboxes.Single().Address);
        Assert.Equal("admin@example.com", message.To.Mailboxes.Single().Address);
        Assert.Equal("Đặt lại mật khẩu App", message.Subject);
        Assert.Contains("Võ Tuấn Kiệt", message.HtmlBody);
        Assert.Contains("123456", message.HtmlBody);
        var data = Assert.IsType<ResetPasswordMailData>(mailEvent.Data);
        Assert.Contains(data.ResetUrl, message.HtmlBody);
        Assert.Contains("123456", message.TextBody);
        Assert.Contains("10 phút", message.TextBody);
    }

    [Fact]
    public async Task mails_carry_the_configured_site_name()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var settings = (TestSiteSettings)host.GetRequiredService<ISiteSettingsReader>();
        settings.Value = SiteSettings.Default with { Name = "Góc đọc <b>" };
        try
        {
            var received = ReceiveMailAsync(host, timeout.Token);
            await host.GetRequiredService<ISmtpMailSender>()
                .SendAsync(JsonSerializer.SerializeToUtf8Bytes(CreateMailEvent()), timeout.Token);

            var message = MimeMessage.Load(new MemoryStream(await received));
            Assert.Equal("Góc đọc <b>", message.From.Mailboxes.Single().Name);
            Assert.Equal("Đặt lại mật khẩu Góc đọc <b>", message.Subject);
            Assert.Contains("Góc đọc <b>", System.Net.WebUtility.HtmlDecode(message.HtmlBody));
            Assert.DoesNotContain("<b>", message.HtmlBody);
        }
        finally
        {
            settings.Value = SiteSettings.Default;
        }
    }

    [Fact]
    public async Task smtp_sender_renders_and_sends_complete_login_otp_email()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = ReceiveMailAsync(host, timeout.Token);
        var sender = host.GetRequiredService<ISmtpMailSender>();
        var mailEvent = new MailEvent(
            "login-otp-event-1",
            MailEventActions.LoginOtp,
            "admin@example.com",
            "Võ Tuấn Kiệt",
            DateTime.UtcNow,
            new LoginOtpMailData("654321", DateTime.UtcNow.AddMinutes(10), 10));

        await sender.SendAsync(JsonSerializer.SerializeToUtf8Bytes(mailEvent), timeout.Token);

        var message = MimeMessage.Load(new MemoryStream(await received));
        Assert.Equal("Mã đăng nhập App", message.Subject);
        Assert.Contains("Võ Tuấn Kiệt", message.HtmlBody);
        Assert.Contains("654321", message.HtmlBody);
        Assert.Contains("654321", message.TextBody);
        Assert.Contains("10 phút", message.TextBody);
    }

    [Theory]
    [InlineData(true, 1005L)]
    [InlineData(false, 1002L)]
    public async Task tracked_broadcast_is_accepted_by_smtp_and_activity_survives_new_scopes(
        bool openBeforeDisconnect, long campaign)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var client = host.Host.CreateClient(new() { AllowAutoRedirect = false });
        async Task LoadPixelAsync(byte[] payload)
        {
            var document = new HtmlAgilityPack.HtmlDocument();
            document.LoadHtml(Assert.IsType<string>(MimeMessage.Load(new MemoryStream(payload)).HtmlBody));
            var pixel = new Uri(Assert.Single(document.DocumentNode.Descendants("img")).Attributes["src"].Value);
            Assert.Equal("https://blog.test", pixel.GetLeftPart(UriPartial.Authority));
            using var image = await client.GetAsync(pixel.PathAndQuery, timeout.Token);
            image.EnsureSuccessStatusCode();
            Assert.Equal("image/gif", image.Content.Headers.ContentType?.MediaType);
        }
        var received = ReceiveMailAsync(host, timeout.Token, openBeforeDisconnect ? LoadPixelAsync : null);
        var message = new MailEvent("tracked", MailEventActions.Broadcast, "reader@example.com", "Reader",
            DateTime.UtcNow, new BroadcastMailData("News", "<a href='https://blog.test/story'>Read</a>",
                BroadcastId: campaign, Position: 1));
        await host.GetRequiredService<ISmtpMailSender>().SendAsync(JsonSerializer.SerializeToUtf8Bytes(message), timeout.Token);
        var html = MimeMessage.Load(new MemoryStream(await received)).HtmlBody;
        await using var scope = host.Host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        var delivery = await db.BroadcastDeliveries.SingleAsync(d => d.BroadcastId == campaign);
        Assert.Equal("sent", delivery.Status);
        Assert.True(delivery.Id > 0);
        var codec = scope.ServiceProvider.GetRequiredService<BroadcastLinkCodec>();
        var path = $"/b/{codec.Encode(delivery.Id)}";
        Assert.Contains($"https://blog.test{path}/c/0", html);
        Assert.Contains($"{path}/feedback", html);
        if (!openBeforeDisconnect) await LoadPixelAsync(await received);
        Assert.Equal(1, await db.BroadcastInteractions.CountAsync(i => i.DeliveryId == delivery.Id && i.Kind == "open"));
        using var click = await client.GetAsync(path + "/c/0");
        Assert.Equal("https://blog.test/story", click.Headers.Location?.AbsoluteUri);
        using var response = await client.PostAsync(path + "/feedback", new FormUrlEncodedContent(
            new Dictionary<string,string> { ["rating"] = "5", ["comment"] = "Helpful" }));
        response.EnsureSuccessStatusCode();
        Assert.Equal(3, await db.BroadcastInteractions.CountAsync(i => i.DeliveryId == delivery.Id));
        var tracking = scope.ServiceProvider.GetRequiredService<BroadcastTrackingService>();
        var report = await tracking.GetAsync(campaign, default);
        var row = Assert.Single(report.Recipients);
        Assert.Equal(1, row.Opens);
        Assert.Equal(1, row.Clicks);
        Assert.Equal(1, row.Replies);
        Assert.Equal(5, row.Rating);
        Assert.Equal("Helpful", row.Feedback);
        Assert.Equal(1, Assert.Single(report.Links).Visitors);
        Assert.Equal(1, report.Days.Sum(day => day.Replies));
    }

    [Fact]
    public async Task smtp_sender_sends_pre_rendered_broadcast_email()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = ReceiveMailAsync(host, timeout.Token);
        var sender = host.GetRequiredService<ISmtpMailSender>();
        var mailEvent = new MailEvent(
            "broadcast-event-1",
            MailEventActions.Broadcast,
            "subscriber@example.com",
            "Subscriber",
            DateTime.UtcNow,
            new BroadcastMailData(
                "Bản tin tuần",
                "<h1>Xin chào Subscriber</h1><p>{{ content_is_already_rendered }}</p>",
                1003L,
                1,
                "Xin chào Subscriber"));

        await sender.SendAsync(JsonSerializer.SerializeToUtf8Bytes(mailEvent), timeout.Token);

        var message = MimeMessage.Load(new MemoryStream(await received));
        Assert.Equal("subscriber@example.com", message.To.Mailboxes.Single().Address);
        Assert.Equal("Bản tin tuần", message.Subject);
        Assert.Contains("Xin chào Subscriber", message.HtmlBody);
        Assert.Contains("{{ content_is_already_rendered }}", message.HtmlBody);
        Assert.Contains("/open.gif", message.HtmlBody);
        Assert.NotNull(message.TextBody);
        Assert.StartsWith("Xin chào Subscriber", message.TextBody);
        Assert.Contains("/newsletter/unsubscribe?token=", message.TextBody);
        Assert.Contains("/newsletter/unsubscribe?token=", message.Headers["List-Unsubscribe"]);
    }

    [Fact]
    public async Task smtp_sender_ignores_unsupported_actions()
    {
        var sender = host.GetRequiredService<ISmtpMailSender>();
        var mailEvent = CreateMailEvent() with { Action = "unsupported" };

        await sender.SendAsync(JsonSerializer.SerializeToUtf8Bytes(mailEvent));
    }

    [Fact]
    public async Task smtp_sender_rejects_action_and_payload_type_mismatch()
    {
        var sender = host.GetRequiredService<ISmtpMailSender>();
        var mailEvent = CreateMailEvent() with { Action = MailEventActions.Broadcast };

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync(JsonSerializer.SerializeToUtf8Bytes(mailEvent)));

        Assert.Contains(nameof(BroadcastMailData), exception.Message);
    }

    [Fact]
    public async Task smtp_sender_rejects_null_payload()
    {
        var sender = host.GetRequiredService<ISmtpMailSender>();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            sender.SendAsync("null"u8.ToArray()));

        Assert.Equal("Invalid mail event payload.", exception.Message);
    }

    [Fact]
    public void smtp_options_default_to_gmail_ssl()
    {
        var options = new SmtpOptions();

        Assert.Equal("smtp.gmail.com", options.Host);
        Assert.Equal(465, options.Port);
        Assert.True(options.UseSsl);
    }

    private static MailEvent CreateMailEvent() => new(
        "event-1",
        MailEventActions.ResetPassword,
        "admin@example.com",
        "Võ Tuấn Kiệt",
        DateTime.UtcNow,
        new ResetPasswordMailData(
            "123456",
            "https://app.example/reset-password?token=abc&email=admin%40example.com",
            DateTime.UtcNow.AddMinutes(10),
            10));

    private static async Task<byte[]> ReceiveMailAsync(host_notification host, CancellationToken cancellationToken,
        Func<byte[], Task>? beforeDisconnect = null)
    {
        using var client = await host.AcceptSmtpClientAsync(cancellationToken);
        using var stream = client.GetStream();
        using var reader = new StreamReader(stream, leaveOpen: true);
        using var writer = new StreamWriter(stream, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 localhost SMTP ready");
        using var payload = new MemoryStream();
        var inData = false;

        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            if (inData)
            {
                if (line == ".")
                {
                    await writer.WriteLineAsync("250 OK");
                    inData = false;
                    continue;
                }

                if (line.StartsWith("..", StringComparison.Ordinal))
                    line = line[1..];
                await payload.WriteAsync(System.Text.Encoding.UTF8.GetBytes(line + "\r\n"), cancellationToken);
                continue;
            }

            if (line.StartsWith("EHLO ", StringComparison.OrdinalIgnoreCase))
                await writer.WriteLineAsync("250 localhost");
            else if (line.StartsWith("MAIL FROM:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("RCPT TO:", StringComparison.OrdinalIgnoreCase))
                await writer.WriteLineAsync("250 OK");
            else if (line == "DATA")
            {
                inData = true;
                await writer.WriteLineAsync("354 Start mail input");
            }
            else if (line == "QUIT")
            {
                if (beforeDisconnect != null) await beforeDisconnect(payload.ToArray());
                await writer.WriteLineAsync("221 Bye");
                break;
            }
            else
                throw new InvalidOperationException($"Unexpected SMTP command: {line}");
        }

        return payload.ToArray();
    }
}
