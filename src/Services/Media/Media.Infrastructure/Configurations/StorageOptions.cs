namespace Media.Infrastructure.Configurations;

public class StorageOptions
{
    public const string SectionName = "Storage";
    public string LocalPath { get; set; } = "./uploads";
    public string BaseUrl { get; set; } = "http://localhost:5103/uploads";
}
