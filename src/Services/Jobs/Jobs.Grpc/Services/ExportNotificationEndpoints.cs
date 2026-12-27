using System.Net.WebSockets;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Jobs.Application.Exports;
using Jobs.Application.Interfaces;
using Jobs.Application.Services;
using Microsoft.IdentityModel.Tokens;

namespace Jobs.Grpc.Services;

public static class ExportNotificationEndpoints
{
    public static IEndpointRouteBuilder MapExportNotifications(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/ws/exports", HandleSocketAsync);
        return endpoints;
    }

    private static async Task HandleSocketAsync(
        HttpContext context,
        ExportSocketTokenValidator tokenValidator,
        IExportNotificationSocketRegistry sockets,
        IJobService jobs)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        using var authenticationTimeout = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
        authenticationTimeout.CancelAfter(TimeSpan.FromSeconds(10));
        string? authentication;
        try
        {
            authentication = await ReceiveAsync(socket, authenticationTimeout.Token);
        }
        catch (OperationCanceledException) when (authenticationTimeout.IsCancellationRequested)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Authentication timed out",
                context.RequestAborted);
            return;
        }
        catch (WebSocketException)
        {
            return;
        }

        if (authentication == null)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Authentication required", context.RequestAborted);
            return;
        }

        SocketAuthenticationMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<SocketAuthenticationMessage>(authentication,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            message = null;
        }

        ClaimsPrincipal principal;
        try
        {
            if (message?.Type != "authenticate" || string.IsNullOrWhiteSpace(message.AccessToken))
                throw new SecurityTokenException("Authentication required");
            principal = tokenValidator.Validate(message.AccessToken);
        }
        catch
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid access token", context.RequestAborted);
            return;
        }

        if (!long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId) || userId <= 0)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "Invalid user", context.RequestAborted);
            return;
        }

        context.User = principal;
        using var registration = sockets.Register(userId, socket);
        try
        {
            if (!await registration.SendAsync(
                    JsonSerializer.SerializeToUtf8Bytes(new { type = "ready" }), context.RequestAborted)) return;
            while (socket.State == WebSocketState.Open && !context.RequestAborted.IsCancellationRequested)
            {
                var payload = await ReceiveAsync(socket, context.RequestAborted);
                if (payload == null) break;
                await HandleMessageAsync(payload, userId, registration, jobs, context.RequestAborted);
            }
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
        catch (WebSocketException) { }
    }

    private static async Task HandleMessageAsync(
        string payload,
        long userId,
        Registration registration,
        IJobService jobService,
        CancellationToken cancellationToken)
    {
        SocketWatchMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<SocketWatchMessage>(payload,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return;
        }

        if (message?.Type != "watch" || message.JobIds is not { Count: > 0 }) return;
        var ids = message.JobIds
            .Select(value => long.TryParse(value, out var id) && id > 0 ? id : (long?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .Take(500)
            .ToList();
        if (ids.Count == 0) return;

        var result = await jobService.GetOwnedAsync(ids, cancellationToken);
        if (!result.IsSuccess) return;
        var jobs = result.Value!;

        foreach (var id in ids)
        {
            var response = jobs.TryGetValue(id, out var job)
                ? SerializeJob(job)
                : JsonSerializer.SerializeToUtf8Bytes(new
                {
                    type = "export-job-missing",
                    jobId = id.ToString()
                });
            if (!await registration.SendAsync(response, cancellationToken)) return;
        }
    }

    private static byte[] SerializeJob(ExportJob job) =>
        JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "export-job-changed",
            jobId = job.Id.ToString(),
            status = job.Status.ToString(),
            resourceType = job.ResourceType,
            format = job.Format,
            progress = job.Progress,
            fileName = job.FileName ?? "",
            error = job.Error ?? ""
        });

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
        WebSocket socket, WebSocketCloseStatus status, string description, CancellationToken cancellationToken)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseAsync(status, description, cancellationToken);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException or
                                           ObjectDisposedException)
        { }
    }

    private sealed record SocketAuthenticationMessage(string Type, string AccessToken);
    private sealed record SocketWatchMessage(string Type, List<string>? JobIds);
}
