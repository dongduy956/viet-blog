namespace Contracts.Common;

public static class PermissionChecker
{
    public static bool HasPermission(string permClaim, string requiredModule, long requiredActionBit)
    {
        if (string.IsNullOrWhiteSpace(permClaim)) return false;
        var parts = permClaim.Split(':');
        if (parts.Length != 2) return false;
        if (!parts[0].Equals(requiredModule, StringComparison.OrdinalIgnoreCase)) return false;
        if (!long.TryParse(parts[1], out var mask)) return false;
        return (mask & requiredActionBit) == requiredActionBit;
    }

    public static bool HasAnyPermission(IEnumerable<string> permClaims, string requiredModule, long requiredActionBit, bool hasGrantAllPermissions)
        => hasGrantAllPermissions || permClaims.Any(c => HasPermission(c, requiredModule, requiredActionBit));
}
