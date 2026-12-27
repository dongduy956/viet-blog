namespace Reporting.Domain.Entities;

public sealed class ReportUserEntity : IReportEntity
{
    public long Id { get; set; }
    public string Email { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsEmailConfirmed { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime EntityUpdatedAt { get; set; }
    public string RoleIdsJson { get; set; } = "[]";
    public string RoleCodesJson { get; set; } = "[]";
    public string RoleNamesJson { get; set; } = "[]";
}
