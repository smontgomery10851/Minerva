namespace Minerva.Core.DTOs;

public record DeploymentRun
{
    public string Id { get; init; } = string.Empty;
    public string PipelineName { get; init; } = string.Empty;
    public string Provider { get; init; } = string.Empty; // "GitHub" | "AzureDevOps"
    public string RepoName { get; init; } = string.Empty;
    public DeploymentStatus Status { get; init; }
    public string Branch { get; init; } = string.Empty;
    public string? TriggeredBy { get; init; }
    public string? CommitMessage { get; init; }
    public DateTime StartedUtc { get; init; }
    public DateTime? FinishedUtc { get; init; }
    public string? Url { get; init; }
}

public enum DeploymentStatus
{
    Unknown,
    Queued,
    InProgress,
    Success,
    Failed,
    Cancelled
}
