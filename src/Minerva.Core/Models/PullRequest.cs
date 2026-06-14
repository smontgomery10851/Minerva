namespace Minerva.Core.Models;

public class PullRequest : BaseEntity
{
    public int RepositoryId { get; set; }
    public string ExternalId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string SourceBranch { get; set; } = string.Empty;
    public string TargetBranch { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public PullRequestStatus Status { get; set; }
    public string? Url { get; set; }
    public string? LinkedTicketId { get; set; }
    public string Provider { get; set; } = string.Empty; // "GitHub" | "AzureDevOps"
    public DateTime? MergedUtc { get; set; }
    public DateTime? ClosedUtc { get; set; }
    public DateTime? ReviewRequestedUtc { get; set; }
    public List<string> Reviewers { get; set; } = [];
}

public enum PullRequestStatus
{
    Draft,
    Open,
    ChangesRequested,
    Approved,
    Merged,
    Closed
}
