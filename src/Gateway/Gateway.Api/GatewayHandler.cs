using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Jobs;
using Contracts.Results;
using Gateway.Api.Configurations;
using Google.Protobuf;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Gateway.Api;

internal static class GatewayHandler
{
    private const int MaxGrpcUploadMessageSize = 24 * 1024 * 1024;

    public static IEndpointRouteBuilder UseHandleRequest(this IEndpointRouteBuilder builder)
    {
        builder.Map("/api/{**path}", HandleAsync).RequireRateLimiting("Fixed").WithTags("Gateway");
        return builder;
    }

    private static async Task HandleAsync
    (
        HttpContext context,
        IOptions<JwtOptions> jwtOptions,
        RsaSecurityKey signingKey,
        IOptions<ServiceAddressesOptions> serviceAddressesOptions,
        IOptions<List<GatewayRouteConfig>> routeConfig,
        IHttpClientFactory httpClientFactory
    )
    {
        var dispatcher = new GrpcDispatcher();
        var serviceAddresses = CreateServiceAddresses(serviceAddressesOptions.Value);
        var path = context.Request.Path.Value ?? "/";
        var method = context.Request.Method;

        var routes = routeConfig.Value;
        var route = MatchRoute(routes, method, path);

        if (route == null)
        {
            await WriteFailureAsync(context, StatusCodes.Status404NotFound, "Route not found");
            return;
        }

        string? bearerToken = null;
        long? userId = null;
        var permissions = new List<string>();
        var hasGrantAllPermissions = false;

        var authHeader = context.Request.Headers["Authorization"].FirstOrDefault();
        var hasBearerToken = authHeader?.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) == true;

        if (route.RequireAuth && !hasBearerToken)
        {
            await WriteFailureAsync(context, StatusCodes.Status401Unauthorized, "Authentication required");
            return;
        }

        if (hasBearerToken)
        {
            bearerToken = authHeader!["Bearer ".Length..].Trim();

            try
            {
                var jwtHandler = new JwtSecurityTokenHandler();
                var result = jwtHandler.ValidateToken(bearerToken, new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = signingKey,
                    ValidateIssuer = true,
                    ValidIssuer = jwtOptions.Value.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtOptions.Value.Audience,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero
                }, out _);

                userId = long.TryParse(result.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var uid) ? uid : null;
                permissions = result.FindAll("perm").Select(c => c.Value).ToList();
                hasGrantAllPermissions = result.HasClaim(c => c.Type == "grant_all_permissions" && c.Value == "true");
            }
            catch when (!route.RequireAuth)
            {
                bearerToken = null;
                userId = null;
                permissions.Clear();
                hasGrantAllPermissions = false;
            }
            catch
            {
                await WriteFailureAsync(context, StatusCodes.Status401Unauthorized, "Invalid token");
                return;
            }
        }

        if (!string.IsNullOrEmpty(route.RequiredModule) && route.RequiredActionBit.HasValue)
        {
            if (!PermissionChecker.HasAnyPermission(permissions, route.RequiredModule, route.RequiredActionBit.Value, hasGrantAllPermissions))
            {
                await WriteFailureAsync(context, StatusCodes.Status403Forbidden, "Insufficient permissions");
                return;
            }
        }

        if (!serviceAddresses.TryGetValue(route.ServiceName.ToLower(), out var address))
        {
            await WriteFailureAsync(context, StatusCodes.Status502BadGateway, $"Unknown service: {route.ServiceName}");
            return;
        }

        using var httpClient = httpClientFactory.CreateClient(GrpcDispatcher.HttpClientName);
        using var channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
        {
            HttpClient = httpClient,
            MaxSendMessageSize = MaxGrpcUploadMessageSize
        });

        try
        {
            if (route.StreamFile && HasBody(method) && !context.Request.HasJsonContentType())
            {
                await WriteFailureAsync(context, StatusCodes.Status415UnsupportedMediaType, "Content-Type must be application/json.");
                return;
            }
            var args = await BuildArgsAsync(context, route);
            TimeSpan? timeout = route.TimeoutSeconds is > 0 ? TimeSpan.FromSeconds(route.TimeoutSeconds.Value) : null;
            if (route.StreamFile)
            {
                using var call = dispatcher.DispatchFile(channel, route.ServiceName, route.GrpcMethod ?? "", args,
                    bearerToken, context.RequestAborted, timeout, ClientHeaders(context));
                await WriteFileAsync(context, call);
                return;
            }
            if (route.StreamJson)
            {
                await WriteJsonLinesAsync(context, dispatcher.DispatchStream(channel, route.ServiceName,
                    route.GrpcMethod ?? "", args, bearerToken, context.RequestAborted, timeout));
                return;
            }
            context.Response.ContentType = "application/json";
            var dispatchResult = await dispatcher.DispatchAsync(channel, route.ServiceName, route.GrpcMethod ?? "", args,
                bearerToken, context.RequestAborted, timeout, ClientHeaders(context));

            if (dispatchResult.Result is { Success: false } failure)
            {
                await WriteFailureAsync(
                    context,
                    NormalizeErrorStatusCode(failure.StatusCode),
                    failure.Errors.Select(error => error.Message));
                return;
            }

            await context.Response.WriteAsync(
                ServiceResult.Success(ParseResponseData(dispatchResult.Json)).ToJson());
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested) { }
        catch (RpcException exception) when (context.RequestAborted.IsCancellationRequested && exception.StatusCode == StatusCode.Cancelled) { }
        catch (JsonException)
        {
            await WriteFailureAsync(context, StatusCodes.Status400BadRequest, "Invalid request body.");
        }
        catch (RpcException rex)
        {
            var statusCode = rex.Status.StatusCode switch
            {
                StatusCode.Unauthenticated => 401,
                StatusCode.PermissionDenied => 403,
                StatusCode.NotFound => 404,
                StatusCode.AlreadyExists => 409,
                StatusCode.InvalidArgument or StatusCode.FailedPrecondition or StatusCode.OutOfRange => 400,
                StatusCode.Unimplemented => 501,
                StatusCode.Unavailable => 503,
                StatusCode.DeadlineExceeded => 504,
                _ => 502
            };
            await WriteFailureAsync(context, statusCode, rex.Status.Detail);
        }
        catch (Exception ex)
        {
            await WriteFailureAsync(context, StatusCodes.Status502BadGateway, $"Service error: {ex.Message}");
        }
    }

    /// <summary>For the audit log: behind the Gateway a service sees only the Gateway.</summary>
    private static Metadata ClientHeaders(HttpContext context)
    {
        var agent = context.Request.Headers.UserAgent.ToString();
        return new Metadata
        {
            { AuditInterceptor.ClientAddressHeader, context.Connection.RemoteIpAddress?.ToString() ?? string.Empty },
            { AuditInterceptor.ClientAgentHeader, new string(agent.Where(letter => letter is >= ' ' and <= '~').Take(300).ToArray()) }
        };
    }

    private static Dictionary<string, string> CreateServiceAddresses(ServiceAddressesOptions addresses) =>
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["auth"] = addresses.Auth,
            ["user"] = addresses.Auth,
            ["permission"] = addresses.Auth,
            ["role"] = addresses.Auth,
            ["post"] = addresses.Post,
            ["category"] = addresses.Post,
            ["series"] = addresses.Post,
            ["tag"] = addresses.Post,
            ["shortlink"] = addresses.Post,
            ["media"] = addresses.Media,
            ["notification"] = addresses.Notification,
            ["job"] = addresses.Jobs,
            ["reporting"] = addresses.Reporting,
            ["assistant"] = addresses.Assistant
        };

    private static async Task WriteFileAsync(HttpContext context, AsyncServerStreamingCall<ExportFileChunk> call)
    {
        var headers = await call.ResponseHeadersAsync;
        if (headers.GetValue("x-export-job-id") is { } jobId)
            context.Response.Headers["X-Export-Job-Id"] = jobId;
        if (!await call.ResponseStream.MoveNext(context.RequestAborted))
            throw new RpcException(new Status(StatusCode.Internal, "Export service returned no file."));
        var file = call.ResponseStream.Current;
        if (file.GetResponseResult() is { Success: false } failure)
        {
            await WriteFailureAsync(
                context,
                NormalizeErrorStatusCode(failure.StatusCode),
                failure.Errors.Select(error => error.Message));
            return;
        }
        context.Response.ContentType = file.ContentType;
        context.Response.ContentLength = file.FileSize;
        context.Response.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileNameStar = file.FileName
        }.ToString();
        context.Response.Headers.CacheControl = "no-store";
        while (await call.ResponseStream.MoveNext(context.RequestAborted))
            await context.Response.Body.WriteAsync(call.ResponseStream.Current.Data.Memory, context.RequestAborted);
    }

    private static async Task WriteJsonLinesAsync(HttpContext context, IAsyncEnumerable<IMessage> messages)
    {
        await foreach (var message in messages)
        {
            var failure = message.GetResponseResult() is { Success: false } result ? result : null;
            var errors = failure?.Errors.Select(error => error.Message);
            var statusCode = failure == null ? StatusCodes.Status200OK : NormalizeErrorStatusCode(failure.StatusCode);
            if (failure != null && !context.Response.HasStarted)
            {
                await WriteFailureAsync(context, statusCode, errors!);
                return;
            }
            if (!context.Response.HasStarted)
            {
                context.Response.ContentType = "application/x-ndjson";
                // no-transform keeps Next.js from compressing, and the other header keeps nginx from buffering the lines.
                context.Response.Headers.CacheControl = "no-store, no-transform";
                context.Response.Headers["X-Accel-Buffering"] = "no";
            }
            var line = failure == null
                ? GrpcResponseJsonFormatter.Format(message)
                : JsonSerializer.Serialize(new { hasError = true, statusCode, errors });
            await context.Response.WriteAsync(line + "\n", context.RequestAborted);
            await context.Response.Body.FlushAsync(context.RequestAborted);
        }
    }

    private static Task WriteFailureAsync(HttpContext context, int statusCode, string message)
        => WriteFailureAsync(context, statusCode, [message]);

    private static Task WriteFailureAsync(HttpContext context, int statusCode, IEnumerable<string> messages)
    {
        if (context.Response.HasStarted)
        {
            context.Abort();
            return Task.CompletedTask;
        }
        context.Response.ContentLength = null;
        context.Response.Headers.Remove("Content-Disposition");
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        var errors = messages.Select(message => new ServiceError(statusCode, "gateway_error", message));
        return context.Response.WriteAsync(ServiceResult<object?>.Failure(errors).ToJson());
    }

    private static int NormalizeErrorStatusCode(int statusCode) =>
        statusCode is >= 400 and <= 599 ? statusCode : StatusCodes.Status500InternalServerError;

    private static object? ParseResponseData(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try { return JsonSerializer.Deserialize<JsonElement>(json); }
        catch (JsonException) { return json; }
    }

    private static async Task<Dictionary<string, object?>> BuildArgsAsync(HttpContext context, GatewayRouteConfig route)
    {
        var args = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var (key, value) in context.Request.Query)
            args[key] = value.ToString();

        if (HasBody(context.Request.Method))
            await AddBodyArgumentsAsync(context.Request, args, validateJson: route.StreamFile);

        AddPathArguments(context, route, args);

        if (route.ServiceName.Equals("auth", StringComparison.OrdinalIgnoreCase))
            args["ipAddress"] = context.Connection.RemoteIpAddress?.ToString() ?? "";

        return args;
    }

    private static bool HasBody(string method) =>
        method.Equals("POST", StringComparison.OrdinalIgnoreCase) ||
        method.Equals("PUT", StringComparison.OrdinalIgnoreCase) ||
        method.Equals("PATCH", StringComparison.OrdinalIgnoreCase) ||
        method.Equals("DELETE", StringComparison.OrdinalIgnoreCase);

    private static async Task AddBodyArgumentsAsync(HttpRequest request, Dictionary<string, object?> args, bool validateJson)
    {
        if (request.HasFormContentType)
        {
            await AddFormArgumentsAsync(request, args);
            return;
        }

        request.EnableBuffering();
        using var reader = new StreamReader(request.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync();
        request.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(body))
        {
            if (validateJson) throw new JsonException("Request body is required.");
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                if (validateJson) throw new JsonException("Request body must be an object.");
                return;
            }

            foreach (var property in document.RootElement.EnumerateObject())
                args[property.Name] = property.Value.Clone();
        }
        catch (JsonException) when (!validateJson)
        {
            // Invalid JSON is passed through as an empty argument set and handled by the downstream service.
        }
    }

    private static async Task AddFormArgumentsAsync(HttpRequest request, Dictionary<string, object?> args)
    {
        var form = await request.ReadFormAsync();
        foreach (var field in form.Where(field => field.Value.Count == 1))
            args[field.Key] = field.Value[0];

        foreach (var file in form.Files)
        {
            using var stream = new MemoryStream();
            await file.CopyToAsync(stream);
            args[file.Name] = stream.ToArray();
        }
    }

    private static void AddPathArguments(HttpContext context, GatewayRouteConfig route, Dictionary<string, object?> args)
    {
        foreach (var (key, value) in context.Request.RouteValues)
            if (key != null && value != null)
                args[key] = value;

        foreach (var (key, value) in ExtractPathParameters(route.HttpPath, context.Request.Path.Value ?? string.Empty))
            args[key] = value;
    }

    /// <summary>
    /// Extracts named parameters from the actual URL path based on the route pattern.
    /// e.g. pattern "/api/roles/{id}" and actual "/api/roles/42" yields { "id": "42" }.
    /// </summary>
    private static Dictionary<string, string> ExtractPathParameters(string pattern, string actual)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (!pattern.StartsWith('/')) pattern = '/' + pattern;
        if (!actual.StartsWith('/')) actual = '/' + actual;

        var pSegs = pattern.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var aSegs = actual.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (pSegs.Length != aSegs.Length) return result;

        for (int i = 0; i < pSegs.Length; i++)
        {
            var p = pSegs[i];
            var a = aSegs[i];

            if (p.Length > 2 && p[0] == '{' && p[^1] == '}')
            {
                var paramName = p[1..^1]; // strip { and }
                result[paramName] = a;
            }
        }

        return result;
    }

    internal static GatewayRouteConfig? MatchRoute(List<GatewayRouteConfig> routes, string method, string path)
    {
        return routes
            .Where(route => route.HttpMethod.Equals(method, StringComparison.OrdinalIgnoreCase) && MatchPath(route.HttpPath, path))
            .OrderByDescending(route => route.HttpPath.Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Count(segment => !(segment.Length > 2 && segment[0] == '{' && segment[^1] == '}')))
            .FirstOrDefault();
    }

    private static bool MatchPath(string pattern, string actual)
    {
        if (!pattern.StartsWith('/')) pattern = '/' + pattern;
        if (!actual.StartsWith('/')) actual = '/' + actual;

        var pSegs = pattern.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var aSegs = actual.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (pSegs.Length != aSegs.Length) return false;

        for (int i = 0; i < pSegs.Length; i++)
        {
            var p = pSegs[i];
            var a = aSegs[i];
            if (p.Length > 2 && p[0] == '{' && p[^1] == '}') continue;
            if (!string.Equals(p, a, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }
}
