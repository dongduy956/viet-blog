namespace Auth.Domain.Entities;

public class RolePermissionEntity
{
    public long RoleId { get; set; }
    public long ModuleId { get; set; }
    public long PermissionMask { get; set; }

    public RoleEntity Role { get; set; } = null!;
    public ModuleEntity Module { get; set; } = null!;
}
