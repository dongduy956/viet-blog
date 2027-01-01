using Microsoft.AspNetCore.Authorization;

namespace Assistant.Application.Tools;

/// <summary>Limits a tool to callers holding any permission. The tool checks the exact one for what was asked.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireStaffAttribute() : AuthorizeAttribute(PolicyName)
{
    internal const string PolicyName = "staff";
}
