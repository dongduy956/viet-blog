namespace Contracts.Configurations;

public sealed class ExportSourceOptions
{
    public const string SectionName = "Exports";
    public const string KeyHeader = "x-export-service-key";
    public string ServiceKey { get; set; } = string.Empty;
}
