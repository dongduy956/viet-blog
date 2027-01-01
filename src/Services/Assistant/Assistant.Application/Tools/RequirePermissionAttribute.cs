using Microsoft.AspNetCore.Authorization;

namespace Assistant.Application.Tools;

/// <summary>Limits a tool to callers holding a module permission, for example ("posts", 1) to read posts.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    internal const string PolicyPrefix = "perm:";

    public RequirePermissionAttribute(string module, long actionBit)
        : base($"{PolicyPrefix}{module}:{actionBit}")
    {
    }
}
