namespace Media.Infrastructure.Configurations;

public class StorageOptions
{
    public const string SectionName = "Storage";
    // Empty means a folder in the user profile, so files never end up in the source tree.
    public string LocalPath { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = "http://localhost:5103/uploads";
    public CloudinaryOptions Cloudinary { get; set; } = new();

    public string ResolveLocalPath() => Path.GetFullPath(string.IsNullOrWhiteSpace(LocalPath)
        ? Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.Create),
            "VietBlog", "media")
        : LocalPath);
}

public class CloudinaryOptions
{
    public string CloudName { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiSecret { get; set; } = string.Empty;

    private int FilledCount => new[] { CloudName, ApiKey, ApiSecret }.Count(value => !string.IsNullOrWhiteSpace(value));
    public bool IsEnabled => FilledCount == 3;
    public bool IsValid => FilledCount is 0 or 3;
}
