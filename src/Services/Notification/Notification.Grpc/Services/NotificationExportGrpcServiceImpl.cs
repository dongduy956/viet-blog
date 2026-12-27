using System.Security.Cryptography;
using System.Text;
using Contracts.Configurations;
using Contracts.Protos.Notification;
using Contracts.Results;
using Notification.Application.Interfaces;
using Google.Protobuf;
using Grpc.Core;
using Microsoft.Extensions.Options;

namespace Notification.Grpc.Services;

public sealed class NotificationExportGrpcServiceImpl(
    INewsletterApplicationService newsletterService,
    ITelegramApplicationService telegramService,
    IOptions<ExportSourceOptions> options)
    : NotificationExportGrpcService.NotificationExportGrpcServiceBase
{
    public override Task StreamNewsletterSubscriptions(
        SubscriberParams request,
        IServerStreamWriter<SubscriberProfile> responseStream,
        ServerCallContext context) =>
        StreamAsync(
            request,
            responseStream,
            context,
            newsletterService.ListAsync,
            catalog => catalog.Subscribers,
            catalog => catalog.After);

    public override Task StreamTelegramSubscriptions(
        SubscriberParams request,
        IServerStreamWriter<TelegramSubscriberProfile> responseStream,
        ServerCallContext context) =>
        StreamAsync(
            request,
            responseStream,
            context,
            telegramService.ListAsync,
            catalog => catalog.Subscribers,
            catalog => catalog.After);

    private async Task StreamAsync<TCatalog, TProfile>(
        SubscriberParams request,
        IServerStreamWriter<TProfile> responseStream,
        ServerCallContext context,
        Func<SubscriberParams, CancellationToken, Task<ServiceResult<TCatalog>>> list,
        Func<TCatalog, IEnumerable<TProfile>> getItems,
        Func<TCatalog, string> getAfter)
        where TProfile : class, IMessage, new()
    {
        if (!await TryAuthenticateAsync(context, responseStream)) return;

        var filters = request.Clone();
        filters.Before = string.Empty;
        filters.After = string.Empty;
        filters.Limit = 200;

        while (true)
        {
            context.CancellationToken.ThrowIfCancellationRequested();
            var pageResult = await list(filters, context.CancellationToken);
            if (!pageResult.IsSuccess)
            {
                await responseStream.WriteAsync(
                    ServiceResult.Failure(pageResult.Errors)
                        .ToGrpcResponse(() => new TProfile()),
                    context.CancellationToken);
                return;
            }

            var page = pageResult.Value!;
            foreach (var item in getItems(page))
                await responseStream.WriteAsync(item, context.CancellationToken);

            var after = getAfter(page);
            if (string.IsNullOrEmpty(after)) break;
            if (after == filters.After)
            {
                var failure = ServiceResult.Failure(
                    ServiceError.Internal(
                        "Export cursor did not advance",
                        "export_cursor_stalled"));
                await responseStream.WriteAsync(
                    failure.ToGrpcResponse(() => new TProfile()),
                    context.CancellationToken);
                return;
            }

            filters.After = after;
        }
    }

    private async Task<bool> TryAuthenticateAsync<TProfile>(
        ServerCallContext context,
        IServerStreamWriter<TProfile> responseStream)
        where TProfile : class, IMessage, new()
    {
        var expectedKey = options.Value.ServiceKey;
        var suppliedKey = context.RequestHeaders.GetValue(ExportSourceOptions.KeyHeader) ?? string.Empty;
        var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
        var suppliedBytes = Encoding.UTF8.GetBytes(suppliedKey);
        if (expectedKey.Length >= 32 &&
            suppliedBytes.Length == expectedBytes.Length &&
            CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes))
        {
            return true;
        }

        var failure = ServiceResult.Failure(
            ServiceError.Unauthorized(
                "Export service authentication required",
                "export_auth_required"));
        await responseStream.WriteAsync(
            failure.ToGrpcResponse(() => new TProfile()),
            context.CancellationToken);
        return false;
    }
}
