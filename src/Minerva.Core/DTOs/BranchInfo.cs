namespace Minerva.Core.DTOs;

public class BranchInfo
{
    public string Name { get; set; } = string.Empty;
    public DateTime? LastCommitDate { get; set; }
    public string? LastAuthor { get; set; }
    public bool IsMerged { get; set; }
    public bool IsStale { get; set; }
    public bool IsCurrent { get; set; }
    public int? StaleDays { get; set; }
}
