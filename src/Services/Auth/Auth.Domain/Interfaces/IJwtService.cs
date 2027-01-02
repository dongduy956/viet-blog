namespace Auth.Domain.Interfaces;

public interface IJwtService
{
    string GenerateAccessToken(
        long userId,
        string username,
        string? email,
        Dictionary<string, long> permissionMasks,
        bool grantAllPermissions = false,
        string? displayName = null,
        IReadOnlyCollection<string>? roleNames = null,
        bool emailConfirmed = false);
    JwtValidationResult ValidateAccessToken(string accessToken);
}

public sealed record JwtValidationResult(
    bool IsValid,
    long UserId = 0,
    string Username = "",
    IReadOnlyList<string>? Permissions = null,
    bool GrantAllPermissions = false)
{
    public IReadOnlyList<string> PermissionClaims => Permissions ?? [];
}
