using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Contracts.Common;

public sealed class CurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUser(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? PrincipalValue => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => PrincipalValue?.Identity?.IsAuthenticated ?? false;

    public long UserId
    {
        get
        {
            var value = PrincipalValue?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return long.TryParse(value, out var id) ? id : 0;
        }
    }

    public string Username => PrincipalValue?.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;

    public string DisplayName => PrincipalValue?.FindFirst("display_name")?.Value ?? Username;

    public string? Email => PrincipalValue?.FindFirst(ClaimTypes.Email)?.Value;

    public bool GrantAllPermissions =>
        PrincipalValue?.HasClaim(c => c.Type == "grant_all_permissions" && c.Value == "true") ?? false;

    public IReadOnlyCollection<string> Permissions =>
        PrincipalValue?.FindAll("perm").Select(c => c.Value).ToList().AsReadOnly()
            ?? Array.Empty<string>().AsReadOnly();

    ClaimsPrincipal ICurrentUser.Principal => PrincipalValue ?? new ClaimsPrincipal();

    public bool HasPermission(string permission)
    {
        if (string.IsNullOrWhiteSpace(permission)) return false;
        var parts = permission.Split(':');
        if (parts.Length != 2) return false;
        if (!long.TryParse(parts[1], out var actionBit)) return false;
        return PermissionChecker.HasAnyPermission(Permissions, parts[0], actionBit, GrantAllPermissions);
    }

    public bool HasClaim(string type, string value) =>
        PrincipalValue?.HasClaim(type, value) ?? false;
}
