using Auth.Domain.Entities;
using Auth.Domain.Interfaces;
using Contracts.Events;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Auth.Application.Services;

public sealed class EmailConfirmationSender(
    IOneTimeTokenStore tokens,
    IMailEventPublisher mail,
    IConfiguration configuration,
    ILogger<EmailConfirmationSender> logger)
{
    public const string Purpose = "confirm-email";
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(3);

    public async Task SendAsync(UserEntity user, CancellationToken cancellationToken = default)
    {
        // With the address, so that the link does not confirm one that was entered later.
        var token = await tokens.CreateAsync(Purpose, $"{user.Id}|{user.Email}", Lifetime, cancellationToken);
        var baseUrl = configuration["EmailConfirmationUrl"] ?? "http://localhost:3000/confirm-email";
        await mail.PublishAsync(new MailEvent(
            Guid.NewGuid().ToString("N"), MailEventActions.ConfirmEmail, user.Email, user.DisplayName, DateTime.UtcNow,
            new ConfirmEmailMailData($"{baseUrl}?token={token}", (int)Lifetime.TotalHours)), cancellationToken);
    }

    /// <summary>For changes that are already saved: the person can ask for another link.</summary>
    public async Task TrySendAsync(UserEntity user, CancellationToken cancellationToken = default)
    {
        try { await SendAsync(user, cancellationToken); }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "The confirmation mail for user {UserId} was not sent", user.Id);
        }
    }
}
