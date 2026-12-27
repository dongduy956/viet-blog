using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Jobs.Application.Imports;
using Jobs.Application.Interfaces;

namespace Jobs.Grpc.Services;

public static class ImportNotificationEndpoints
{
    public static IEndpointRouteBuilder MapImportNotifications(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/ws/imports", HandleSocketAsync);
        return endpoints;
    }

    private static async Task HandleSocketAsync(
        HttpContext context,
        ExportSocketTokenValidator tokenValidator,
        IImportNotificationSocketRegistry sockets,
        IImportJobService jobs)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        string? authentication;
        try { authentication = await ReceiveAsync(socket, timeout.Token); }
        catch (Exception exception) when (exception is OperationCanceledException or WebSocketException)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Authentication required",
                context.RequestAborted);
            return;
        }

        ClaimsPrincipal principal;
        try
        {
            var message = JsonSerializer.Deserialize<SocketAuthenticationMessage>(authentication ?? string.Empty,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (message?.Type != "authenticate" || string.IsNullOrWhiteSpace(message.AccessToken))
                throw new InvalidOperationException();
            principal = tokenValidator.Validate(message.AccessToken);
        }
        catch
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid access token",
                context.RequestAborted);
            return;
        }

        if (!long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) || userId <= 0)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid user", context.RequestAborted);
            return;
        }

        context.User = principal;
        using var registration = sockets.Register(userId, socket);
        if (!await registration.SendAsync(JsonSerializer.SerializeToUtf8Bytes(new { type = "ready" }),
                context.RequestAborted)) return;
        try
        {
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                var payload = await ReceiveAsync(socket, context.RequestAborted);
                if (payload == null) break;
                await HandleMessageAsync(payload, registration, jobs, context.RequestAborted);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or WebSocketException) { }
    }

    private static async Task HandleMessageAsync(
        string payload,
        Registration registration,
        IImportJobService jobs,
        CancellationToken cancellationToken)
    {
        SocketWatchMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<SocketWatchMessage>(payload,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException) { return; }
        if (message?.Type != "watch" || message.JobIds is not { Count: > 0 }) return;

        var ids = message.JobIds.Select(value => long.TryParse(value, out var id) && id > 0 ? id : 0)
            .Where(id => id > 0).Distinct().Take(500).ToArray();
        var result = await jobs.GetOwnedAsync(ids, cancellationToken);
        if (!result.IsSuccess) return;
        foreach (var id in ids)
        {
            var response = result.Value!.TryGetValue(id, out var job)
                ? Serialize(job)
                : JsonSerializer.SerializeToUtf8Bytes(new { type = "import-job-missing", jobId = id.ToString() });
            if (!await registration.SendAsync(response, cancellationToken)) return;
        }
    }

    private static byte[] Serialize(ImportJobModel job)
    {
        ImportCheckpoint? summary = null;
        try
        {
            if (!string.IsNullOrWhiteSpace(job.ResultJson))
                summary = JsonSerializer.Deserialize<ImportCheckpoint>(job.ResultJson);
        }
        catch (JsonException) { }
        return JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "import-job-changed",
            jobId = job.Id.ToString(),
            status = job.Status,
            resourceType = job.ResourceType,
            format = job.Format,
            progress = job.Progress,
            created = summary?.Created ?? 0,
            updated = summary?.Updated ?? 0,
            skipped = summary?.Skipped ?? 0,
            failed = summary?.Failed ?? 0,
            errorFileName = job.ErrorFileName,
            error = job.Error
        });
    }

    private static async Task<string?> ReceiveAsync(WebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        using var content = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close) return null;
            if (result.MessageType != WebSocketMessageType.Text || content.Length + result.Count > 64 * 1024)
                return null;
            content.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(content.ToArray());
        }
    }

    private static async Task CloseAsync(
        WebSocket socket,
        WebSocketCloseStatus status,
        string description,
        CancellationToken cancellationToken)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseAsync(status, description, cancellationToken);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or
                                           ObjectDisposedException) { }
    }

    private sealed record SocketAuthenticationMessage(string Type, string AccessToken);
    private sealed record SocketWatchMessage(string Type, List<string>? JobIds);
}
