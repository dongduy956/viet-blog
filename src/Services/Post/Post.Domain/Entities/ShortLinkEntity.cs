namespace Post.Domain.Entities;

public class ShortLinkEntity
{
    public long Id { get; set; }

    /// <summary>Lowercase. Never changes and is never given to another link, not even after deletion.</summary>
    public string Code { get; set; } = string.Empty;

    /// <summary>post, author or url.</summary>
    public string TargetType { get; set; } = string.Empty;

    /// <summary>The post or author. A slug can change, so it is looked up when the link is opened.</summary>
    public long? TargetId { get; set; }
    public string? TargetUrl { get; set; }

    /// <summary>Created by the share button of the public site. There is one per post or author.</summary>
    public bool IsShared { get; set; }
    public string? Note { get; set; }
    public string? UtmSource { get; set; }
    public string? UtmMedium { get; set; }
    public string? UtmCampaign { get; set; }
    public string? PasswordHash { get; set; }

    /// <summary>Password attempts that were not correct since <see cref="FailedUnlocksSince"/>.</summary>
    public int FailedUnlocks { get; set; }
    public DateTime? FailedUnlocksSince { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsActive { get; set; } = true;
    public long ClickCount { get; set; }
    public DateTime? LastClickedAt { get; set; }
    public long? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
}

/// <summary>Opens of a link per Vietnamese calendar day. Holds nothing about the person who opened it.</summary>
public class ShortLinkClickEntity
{
    public long Id { get; set; }
    public long LinkId { get; set; }
    public DateOnly Day { get; set; }
    public string Source { get; set; } = string.Empty;
    public string Device { get; set; } = string.Empty;
    public long Clicks { get; set; }
}
