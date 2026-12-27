namespace Contracts.Configurations;

public sealed class MediaUploadAuthorizationOptions
{
    public const string SectionName = "MediaUploadAuthorization";
    public const string KeyHeader = "x-media-upload-service-key";

    public string ServiceKey { get; set; } = string.Empty;
}
