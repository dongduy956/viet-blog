using System.Threading.RateLimiting;
using System.Security.Cryptography;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Results;
using Gateway.Api;
using Gateway.Api.Configurations;
using Gateway.Api.Middleware;
using Gateway.Api.Services;
using Observability;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
builder.AddAppObservability("app-gateway");
builder.WebHost.ConfigureKestrel(options =>
    options.Limits.MaxRequestBodySize = 32 * 1024 * 1024);

// Register Options
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<ServiceAddressesOptions>(builder.Configuration.GetSection(ServiceAddressesOptions.SectionName));
builder.Services.Configure<GatewaySecurityOptions>(builder.Configuration.GetSection(GatewaySecurityOptions.SectionName));
builder.Services.AddSingleton<RSA>(provider => RsaKeyHelper.CreateFromPublicKey(
    provider.GetRequiredService<IOptions<JwtOptions>>().Value.PublicKey));
builder.Services.AddSingleton(provider => new RsaSecurityKey(provider.GetRequiredService<RSA>()));
builder.Services.AddHttpClient(GrpcDispatcher.HttpClientName, client => client.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

// Register route config from appsettings
builder.Services.Configure<List<GatewayRouteConfig>>(builder.Configuration.GetSection("Routes"));

// Swagger / OpenAPI with dynamic routes from config + proto
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title = "App Gateway - Dynamic API",
        Version = "v1",
        Description = "Auto-generated from route config and protobuf definitions."
    });

    c.DocumentFilter<DynamicRoutesDocumentFilter>();
});

// Rate Limiting
var rateLimitConfig = builder.Configuration
    .GetSection(GatewaySecurityOptions.SectionName)
    .GetSection("RateLimit")
    .Get<RateLimitOptions>() ?? new();

builder.Services.AddRateLimiter(rateLimiterOptions =>
{
    rateLimiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    rateLimiterOptions.AddPolicy("Fixed", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: GatewayRateLimitPartitioner.CreatePartitionKey(
                httpContext,
                httpContext.RequestServices
                    .GetRequiredService<IOptions<List<GatewayRouteConfig>>>()
                    .Value),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = rateLimitConfig.PermitLimit,
                Window = TimeSpan.FromMinutes(rateLimitConfig.WindowMinutes),
                QueueProcessingOrder = (QueueProcessingOrder)rateLimitConfig.QueueProcessingOrder,
                QueueLimit = rateLimitConfig.QueueLimit,
            }));

    rateLimiterOptions.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            ServiceResult<object?>.Failure(new ServiceError(
                StatusCodes.Status429TooManyRequests,
                "rate_limit_exceeded",
                "Too many requests. Please try again later.")).ToJson(),
            cancellationToken);
    };
});

// CORS
var corsConfig = builder.Configuration
    .GetSection(GatewaySecurityOptions.SectionName)
    .GetSection("Cors")
    .Get<CorsOptions>() ?? new();

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        if (corsConfig.AllowedOrigins.Length == 1 && corsConfig.AllowedOrigins[0] == "*")
        {
            policy.AllowAnyOrigin();
        }
        else
        {
            policy.WithOrigins(corsConfig.AllowedOrigins);
        }

        policy.WithMethods(corsConfig.AllowedMethods);
        policy.WithHeaders(corsConfig.AllowedHeaders);

        if (corsConfig.AllowCredentials && corsConfig.AllowedOrigins.All(o => o != "*"))
        {
            policy.AllowCredentials();
        }
    });
});

var app = builder.Build();
app.MapAppObservability();

// Middleware pipeline
app.UseCors();
app.UseRateLimiter();
app.UseMiddleware<XssProtectionMiddleware>();

// Swagger UI & JSON - only in non-production
if (!app.Environment.IsProduction())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "App Gateway v1");
        c.RoutePrefix = "swagger";
    });
}

// Health check
app.MapGet("/status", () => Results.Ok(ServiceResult.Success(new { status = "healthy", service = "gateway" })));

app.UseHandleRequest();

await app.RunAsync();

public partial class Program;
