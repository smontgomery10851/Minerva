namespace Minerva.Core.Models;

public class AcceptanceCriteria : BaseEntity
{
    public string ClickUpTaskId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public AcStatus Status { get; set; }
    public int SortOrder { get; set; }
}

public enum AcStatus
{
    NotStarted,
    InProgress,
    Implemented,
    Blocked
}
