namespace Post.Application.ShortLinks;

public sealed class ShortLinkOptions
{
    public const string SectionName = "ShortLinks";

    /// <summary>
    /// Public origin of the website, for example https://example.com. It is the one address on which
    /// targets of the site itself are recognised. While empty, links are returned as /s/code.
    /// </summary>
    public string PublicUrl { get; set; } = string.Empty;
}
