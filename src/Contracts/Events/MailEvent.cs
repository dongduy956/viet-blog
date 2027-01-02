using System.Text.Json.Serialization;

namespace Contracts.Events;

public static class MailEventTopics
{
    public const string Mail = "event_mail";
}

public static class MailEventActions
{
    public const string ResetPassword = "reset_password";
    public const string LoginOtp = "login_otp";
    public const string Broadcast = "broadcast";
    public const string ConfirmEmail = "confirm_email";
    public const string ConfirmNewsletter = "confirm_newsletter";
}

public sealed record MailEvent(
    string EventId,
    string Action,
    string RecipientEmail,
    string RecipientName,
    DateTime CreatedAtUtc,
    MailEventData Data);

[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(LoginOtpMailData), MailEventActions.LoginOtp)]
[JsonDerivedType(typeof(ResetPasswordMailData), MailEventActions.ResetPassword)]
[JsonDerivedType(typeof(BroadcastMailData), MailEventActions.Broadcast)]
[JsonDerivedType(typeof(ConfirmEmailMailData), MailEventActions.ConfirmEmail)]
[JsonDerivedType(typeof(ConfirmNewsletterMailData), MailEventActions.ConfirmNewsletter)]
public abstract record MailEventData;

public sealed record ConfirmEmailMailData(string ConfirmUrl, int ExpiresInHours) : MailEventData;

public sealed record ConfirmNewsletterMailData(string ConfirmUrl) : MailEventData;

public sealed record LoginOtpMailData(
    string OtpCode,
    DateTime ExpiresAtUtc,
    int ExpiresInMinutes) : MailEventData;

public sealed record ResetPasswordMailData(
    string ResetCode,
    string ResetUrl,
    DateTime ExpiresAtUtc,
    int ExpiresInMinutes) : MailEventData;

public sealed record BroadcastMailData(
    string Subject,
    string HtmlContent,
    long BroadcastId,
    int Position,
    string? TextContent = null) : MailEventData;
