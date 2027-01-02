using System.Security.Cryptography;
using Assistant.Application.Ai;
using Assistant.Application.Chat;
using Assistant.Application.Tools;
using Assistant.Application.Tools.Actions;
using Assistant.Application.Tools.Admin;
using Contracts.Common;
using Contracts.Configurations;
using Contracts.Protos.Auth;
using Contracts.Protos.Jobs;
using Contracts.Protos.Media;
using Contracts.Protos.Notification;
using Contracts.Protos.Post;
using Contracts.Protos.Reporting;
using Grpc.Health.V1;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.AspNetCore;

namespace Assistant.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        AddChat(services, configuration);
        AddTools(services, configuration);
        return services;
    }

    private static void AddChat(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AssistantOptions>(configuration.GetSection(AssistantOptions.SectionName));
        services.Configure<AiOptions>(configuration.GetSection(AiOptions.SectionName));
        // Created on first use, so the service still starts without an AI key.
        services.AddSingleton<IChatClient>(provider =>
            AiClientFactory.Create(provider.GetRequiredService<IOptions<AiOptions>>().Value));
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<DailyQuestionCounter>();
        services.AddHttpClient(McpToolSessionFactory.HttpClientName);
        services.AddSingleton<McpToolSessionFactory>();
        services.AddScoped<AssistantChatService>();
    }

    /// <summary>Registers the MCP server. Every [McpServerTool] in this assembly is picked up automatically.</summary>
    private static void AddTools(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<ForwardAuthorizationInterceptor>();
        services.AddSingleton<ICurrentUser, CurrentUser>();
        services.AddSingleton<ToolContext>();
        services.AddTransient<SiteLookup>();
        services.AddTransient<StaffLookup>();
        services.AddTransient<TaxonomyLookup>();
        services.AddScoped<ActionRunner>();

        AddClient<AuthGrpcService.AuthGrpcServiceClient>(services, configuration, "Auth");
        AddClient<UserGrpcService.UserGrpcServiceClient>(services, configuration, "Auth");
        AddClient<RoleGrpcService.RoleGrpcServiceClient>(services, configuration, "Auth");
        AddClient<PermissionGrpcService.PermissionGrpcServiceClient>(services, configuration, "Auth");
        AddClient<ShortLinkGrpcService.ShortLinkGrpcServiceClient>(services, configuration, "Post");
        AddClient<PostGrpcService.PostGrpcServiceClient>(services, configuration, "Post");
        AddClient<CategoryGrpcService.CategoryGrpcServiceClient>(services, configuration, "Post");
        AddClient<TagGrpcService.TagGrpcServiceClient>(services, configuration, "Post");
        AddClient<SeriesGrpcService.SeriesGrpcServiceClient>(services, configuration, "Post");
        AddClient<MediaGrpcService.MediaGrpcServiceClient>(services, configuration, "Media");
        AddClient<NotificationGrpcService.NotificationGrpcServiceClient>(services, configuration, "Notification");
        AddClient<JobGrpcService.JobGrpcServiceClient>(services, configuration, "Jobs");
        AddClient<ReportingGrpcService.ReportingGrpcServiceClient>(services, configuration, "Reporting");
        foreach (var service in SystemTools.CheckedServices)
            services.AddGrpcClient<Health.HealthClient>(SystemTools.HealthClientName(service),
                options => options.Address = AddressOf(configuration, service));

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        // Registered as an instance: the JWT library caches the key process-wide, so the container must not dispose it.
        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        services.AddSingleton<RSA>(RsaKeyHelper.CreateFromPublicKey(jwtOptions.PublicKey));
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, RSA>((bearer, jwt, publicKey) => bearer.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new RsaSecurityKey(publicKey),
                ValidateIssuer = true,
                ValidIssuer = jwt.Value.Issuer,
                ValidateAudience = true,
                ValidAudience = jwt.Value.Audience,
                ValidateLifetime = true,
                RequireExpirationTime = true,
                RequireSignedTokens = true,
                ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                ClockSkew = TimeSpan.Zero
            });
        services.AddAuthorization();
        services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();

        services.AddMcpServer()
            .WithHttpTransport(options => options.SessionMode = HttpServerSessionMode.Stateless)
            .WithToolsFromAssembly(typeof(DependencyInjection).Assembly)
            .AddAuthorizationFilters();
    }

    private static void AddClient<TClient>(IServiceCollection services, IConfiguration configuration, string service)
        where TClient : class =>
        services.AddGrpcClient<TClient>(options => options.Address = AddressOf(configuration, service))
            .AddInterceptor<ForwardAuthorizationInterceptor>();

    private static Uri AddressOf(IConfiguration configuration, string service) =>
        new(configuration[$"ServiceAddresses:{service}"]
            ?? throw new InvalidOperationException($"ServiceAddresses:{service} must be configured."));
}
