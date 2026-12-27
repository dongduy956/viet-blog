using System.Security.Claims;

namespace Contracts.Common;

public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    long UserId { get; }

    string Username { get; }

    string DisplayName { get; }

    string? Email { get; }

    bool GrantAllPermissions { get; }

    IReadOnlyCollection<string> Permissions { get; }

    ClaimsPrincipal Principal { get; }

    bool HasPermission(string permission);

    bool HasClaim(string type, string value);
}
