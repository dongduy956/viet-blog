using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Tests;

internal sealed class CurrentUserTestContext : IDisposable
{
    private readonly IHttpContextAccessor accessor;
    private readonly HttpContext? previousContext;

    private CurrentUserTestContext(
        IHttpContextAccessor accessor,
        HttpContext? previousContext)
    {
        this.accessor = accessor;
        this.previousContext = previousContext;
    }

    public static CurrentUserTestContext Use(
        IServiceProvider serviceProvider,
        params string[] permissions)
    {
        var accessor = serviceProvider.GetRequiredService<IHttpContextAccessor>();
        var previousContext = accessor.HttpContext;
        var claims = permissions.Select(permission => new Claim("perm", permission)).ToList();
        claims.Add(new Claim(ClaimTypes.NameIdentifier, "1"));
        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"))
        };
        return new CurrentUserTestContext(accessor, previousContext);
    }

    public void Dispose() => accessor.HttpContext = previousContext;
}
