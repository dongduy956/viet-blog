namespace Auth.Domain.Entities;

public class ExternalLoginEntity
{
    public const string Google = "google";

    public string Provider { get; set; } = string.Empty;
    /// <summary>The ID the provider gives the person. It stays the same when the e-mail address changes.</summary>
    public string Subject { get; set; } = string.Empty;
    public long UserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
