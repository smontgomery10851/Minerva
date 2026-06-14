namespace Minerva.Core.Models;

public class ClickUpTask : BaseEntity
{
    public string ExternalId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Priority { get; set; }
    public string? AssigneeId { get; set; }
    public string? ListId { get; set; }
    public string? ListName { get; set; }
    public string? SpaceId { get; set; }
    public DateTime? DueDate { get; set; }
    public string? Url { get; set; }
    public bool HasUnreadActivity { get; set; }
    public List<AcceptanceCriteria> AcceptanceCriteria { get; set; } = [];
    public List<ClickUpComment> Comments { get; set; } = [];
    public List<ClickUpActivity> Activity { get; set; } = [];
}
