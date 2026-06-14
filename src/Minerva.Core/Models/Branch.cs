namespace Minerva.Core.Models;

public class Branch : BaseEntity
{
    public int RepositoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? TrackingRemote { get; set; }
    public bool IsCurrentBranch { get; set; }
    public bool IsMerged { get; set; }
    public bool IsStale { get; set; }
    public int AheadBy { get; set; }
    public int BehindBy { get; set; }
    public string? LinkedTicketId { get; set; }
    public DateTime? LastCommitUtc { get; set; }
}
