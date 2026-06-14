namespace Minerva.Core.Models;

public class ConflictFile : BaseEntity
{
    public int RepositoryId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string OurContent { get; set; } = string.Empty;
    public string TheirContent { get; set; } = string.Empty;
    public string BaseContent { get; set; } = string.Empty;
    public ConflictResolutionStatus Status { get; set; }
    public string? AiSuggestion { get; set; }
    public string? ResolvedContent { get; set; }
}

public enum ConflictResolutionStatus
{
    Pending,
    InProgress,
    Resolved,
    Deferred
}
