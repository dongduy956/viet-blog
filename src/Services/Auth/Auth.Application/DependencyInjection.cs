using Auth.Application.Interfaces;
using Auth.Application.Services;
using Contracts.Configurations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Auth.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<GrpcOptions>(configuration.GetSection(GrpcOptions.SectionName));
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IRoleService, RoleService>();
        services.AddScoped<ISettingService, SettingService>();
        services.AddScoped<AccessGuard>();
        services.AddScoped<SessionIssuer>();
        services.AddScoped<CredentialGuard>();
        services.AddScoped<EmailConfirmationSender>();
        services.AddScoped<IAccountSecurityService, AccountSecurityService>();
        services.AddScoped<IAuditLogService, AuditLogService>();

        return services;
    }
}
