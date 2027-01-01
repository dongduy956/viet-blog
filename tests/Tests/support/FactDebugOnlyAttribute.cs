using System.Diagnostics;

namespace Tests;

/// <summary>For tests that call a paid or rate-limited service. They run only when started with "Debug Test".</summary>
public sealed class FactDebugOnlyAttribute : FactAttribute
{
    public FactDebugOnlyAttribute()
    {
        if (!Debugger.IsAttached) Skip = "Runs only under a debugger";
    }
}
