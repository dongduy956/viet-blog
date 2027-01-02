using Contracts.Common;

namespace Tests;

internal sealed class TestSiteSettings : ISiteSettingsReader
{
    public SiteSettings Value { get; set; } = SiteSettings.Default;

    public ValueTask<SiteSettings> GetAsync(CancellationToken cancellationToken = default) => new(Value);
}
