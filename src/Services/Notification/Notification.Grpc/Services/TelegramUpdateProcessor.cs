using Contracts.Persistence;
using Notification.Application.Interfaces;
using Notification.Application.Models;
using Notification.Application.Services;
using Notification.Domain.Interfaces;
using Notification.Infrastructure.Configurations;
using Microsoft.Extensions.Options;

namespace Notification.Grpc.Services;

public sealed class TelegramUpdateProcessor(
    ITelegramBotClient botClient,
    IServiceScopeFactory scopeFactory,
    IOptions<TelegramOptions> options,
    ILogger<TelegramUpdateProcessor> logger)
    : ConcurencyProcess<TelegramBotUpdate>(5, logger)
{
    private long offset;

    public async Task ProcessAsync(
        TelegramBotUpdate update,
        CancellationToken cancellationToken = default)
    {
        if (update.MyChatMember is { } membership &&
            string.Equals(membership.Chat.Type, "private", StringComparison.OrdinalIgnoreCase) &&
            membership.NewStatus is "kicked" or "left")
        {
            await using var membershipScope = scopeFactory.CreateAsyncScope();
            var membershipService = membershipScope.ServiceProvider
                .GetRequiredService<ITelegramApplicationService>();
            await membershipService.DeactivateByTelegramUserIdAsync(
                membership.Chat.Id,
                cancellationToken);
            return;
        }

        if (update.Message is not { From: { IsBot: false } sender } message ||
            !string.Equals(message.Chat.Type, "private", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await using var scope = scopeFactory.CreateAsyncScope();
        if (!TryParseCommand(message.Text, out var command, out var argument))
        {
            if (message.ReplyToMessageId is > 0 && message.Chat.Id == sender.Id &&
                message.MessageId > 0 && message.Text?.TrimStart().StartsWith('/') != true)
            {
                await scope.ServiceProvider.GetRequiredService<BroadcastTrackingService>()
                    .ReplyAsync(sender.Id, message.ReplyToMessageId.Value, message.MessageId,
                        message.Text, cancellationToken);
            }
            return;
        }
        var service = scope.ServiceProvider.GetRequiredService<ITelegramApplicationService>();
        switch (command)
        {
            case "start":
                {
                    var result = await service.SubscribeAsync(
                        new TelegramSubscriberRegistration(
                            sender.Id,
                            sender.Username,
                            sender.FirstName,
                            sender.LastName,
                            sender.LanguageCode,
                            argument),
                        cancellationToken);
                    if (!result.IsSuccess)
                    {
                        logger.LogWarning(
                            "Telegram subscription failed for user {TelegramUserId}: {Errors}",
                            sender.Id,
                            string.Join(", ", result.ErrorMessages));
                        await botClient.SendMessageAsync(
                            message.Chat.Id,
                            "Không thể đăng ký nhận thông báo lúc này. Vui lòng thử lại sau.",
                            cancellationToken);
                        return;
                    }

                    var change = result.Value!;
                    var response = change.ConnectTokenInvalid
                        ? "Bạn đã đăng ký nhận thông báo. Liên kết tài khoản web đã hết hạn; hãy tạo liên kết mới nếu cần."
                        : change.AlreadySubscribed
                            ? "Bạn đã đăng ký nhận thông báo từ bot này."
                            : "Đăng ký thành công. Bạn sẽ nhận thông báo mới từ bot này. Dùng /stop để hủy đăng ký.";
                    await botClient.SendMessageAsync(message.Chat.Id, response, cancellationToken);
                    return;
                }
            case "stop":
                await service.UnsubscribeAsync(sender.Id, cancellationToken);
                await botClient.SendMessageAsync(
                    message.Chat.Id,
                    "Bạn đã hủy đăng ký nhận thông báo. Dùng /start để đăng ký lại.",
                    cancellationToken);
                return;
            case "help":
                await botClient.SendMessageAsync(
                    message.Chat.Id,
                    "Dùng /start để nhận thông báo và /stop để ngừng nhận thông báo.",
                    cancellationToken);
                return;
        }
    }

    protected override async Task ReceiveMessageAsync(
        TelegramBotUpdate message,
        CancellationToken cancellationToken)
    {
        await ProcessAsync(message, cancellationToken);
        AdvanceOffset(message.UpdateId + 1);
    }

    protected override async Task<IEnumerable<TelegramBotUpdate>> PrefetchMessageAsync(
        IEnumerable<TelegramBotUpdate> excluded,
        CancellationToken cancellationToken)
    {
        var updates = await botClient.GetUpdatesAsync(
            Interlocked.Read(ref offset),
            options.Value.PollingTimeoutSeconds,
            cancellationToken);
        var excludedIds = excluded.Select(update => update.UpdateId).ToHashSet();
        return updates.Where(update => !excludedIds.Contains(update.UpdateId)).ToArray();
    }

    private void AdvanceOffset(long nextOffset)
    {
        var current = Interlocked.Read(ref offset);
        while (current < nextOffset)
        {
            var observed = Interlocked.CompareExchange(ref offset, nextOffset, current);
            if (observed == current)
                return;

            current = observed;
        }
    }

    private static bool TryParseCommand(
        string? text,
        out string command,
        out string? argument)
    {
        command = string.Empty;
        argument = null;
        if (string.IsNullOrWhiteSpace(text)) return false;

        var trimmed = text.Trim();
        if (!trimmed.StartsWith('/')) return false;

        var separator = trimmed.IndexOf(' ');
        var rawCommand = separator < 0 ? trimmed[1..] : trimmed[1..separator];
        var botSuffix = rawCommand.IndexOf('@');
        if (botSuffix >= 0) rawCommand = rawCommand[..botSuffix];
        command = rawCommand.ToLowerInvariant();
        argument = separator < 0 ? null : trimmed[(separator + 1)..].Trim();
        if (argument?.Length == 0) argument = null;
        return command is "start" or "stop" or "help";
    }
}
