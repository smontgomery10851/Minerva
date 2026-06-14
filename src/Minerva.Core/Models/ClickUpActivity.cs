namespace Minerva.Core.Models;

public class ClickUpActivity : BaseEntity
{
    public string ClickUpTaskId { get; set; } = string.Empty;
    public string FieldChanged { get; set; } = string.Empty;
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string ChangedByName { get; set; } = string.Empty;
    public DateTime ChangedUtc { get; set; }
    public bool IsUnread { get; set; }
}
