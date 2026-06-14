namespace Minerva.Core.Models;

public class ClickUpComment : BaseEntity
{
    public string ClickUpTaskId { get; set; } = string.Empty;
    public string ExternalId { get; set; } = string.Empty;
    public string AuthorName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DateTime PostedUtc { get; set; }
    public bool IsUnread { get; set; }
}
