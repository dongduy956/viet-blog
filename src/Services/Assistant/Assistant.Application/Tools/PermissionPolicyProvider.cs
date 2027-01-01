using Contracts.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Assistant.Application.Tools;

/// <summary>Turns "perm:module:bit" and "staff" policies into the same bitmask check used by the other services.</summary>
public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options)
    : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName == RequireStaffAttribute.PolicyName)
            return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasClaim("grant_all_permissions", "true") ||
                    context.User.FindAll("perm").Any(claim => !claim.Value.EndsWith(":0", StringComparison.Ordinal)))
                .Build());
        if (!policyName.StartsWith(RequirePermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            return base.GetPolicyAsync(policyName);

        var parts = policyName.Split(':');
        var modules = parts[1].Split('|');
        var actionBit = long.Parse(parts[2]);
        return Task.FromResult<AuthorizationPolicy?>(new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireAssertion(context => modules.Any(module => PermissionChecker.HasAnyPermission(
                context.User.FindAll("perm").Select(claim => claim.Value),
                module,
                actionBit,
                context.User.HasClaim("grant_all_permissions", "true"))))
            .Build());
    }
}
