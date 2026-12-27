namespace Auth.Domain.Entities;

public class ModuleActionEntity
{
    public long Id { get; set; }
    public long ModuleId { get; set; }
    public long ActionId { get; set; }

    public ModuleEntity Module { get; set; } = null!;
    public ActionEntity Action { get; set; } = null!;
}
