using System.Globalization;
using Contracts.Common;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;

namespace Assistant.Application.Tools;

/// <summary>Who is asking and in which language.</summary>
public sealed class ToolContext(ICurrentUser user, IHttpContextAccessor accessor)
{
    public ICurrentUser User => user;

    public CultureInfo Culture => ToolText.CultureFor(accessor.HttpContext?.Request.Headers.AcceptLanguage.ToString());

    public string Pick(string vietnamese, string english) => ToolText.Pick(vietnamese, english, Culture);

    public bool CanRead(string module) => user.HasPermission($"{module}:1");

    /// <summary>For tools that cover several modules, before a change is offered that the service would refuse.</summary>
    public void Require(string module, long actionBit)
    {
        if (!user.HasPermission($"{module}:{actionBit}"))
            throw new McpException($"The person asking does not have the permission on {module} that this change needs. " +
                "Tell them so and suggest asking an administrator.");
    }

    /// <summary>Stops a staff tool before it returns an empty result that would read as "there is none".</summary>
    public void RequireRead(string module)
    {
        if (!CanRead(module))
            throw new McpException($"The person asking needs the read permission on {module} to see this. " +
                "Tell them so and suggest asking an administrator.");
    }
}
