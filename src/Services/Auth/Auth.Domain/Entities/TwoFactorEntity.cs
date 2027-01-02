namespace Auth.Domain.Entities;

/// <summary>The authenticator app of an account. Codes are asked for only once <see cref="EnabledAt"/> is set.</summary>
public class TwoFactorEntity
{
    public long UserId { get; set; }
    public string Secret { get; set; } = string.Empty;
    public DateTime? EnabledAt { get; set; }
    /// <summary>Time step of the last accepted code, so that a code works only once.</summary>
    public long LastUsedStep { get; set; }
    /// <summary>Hashes of the recovery codes that were not used yet.</summary>
    public List<string> RecoveryCodes { get; set; } = [];
    public DateTime CreatedAt { get; set; }
}
