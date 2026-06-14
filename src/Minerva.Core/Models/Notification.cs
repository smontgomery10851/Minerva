namespace Minerva.Core.Models;

public class Notification : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public NotificationLevel Level { get; set; }
    public NotificationCategory Category { get; set; }
    public string? SourceId { get; set; }
    public bool IsRead { get; set; }
    public bool IsDismissed { get; set; }
    public string? ActionUrl { get; set; }
}

public enum NotificationLevel { Info, Warning, Critical }

public enum NotificationCategory
{
    PullRequest,
    ClickUpTask,
    Pipeline,
    DevEnvironment,
    Conflict,
    System
}
