namespace Minerva.Core.Models;

public class TicketSummary
{
    public string TicketId { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Url { get; set; }
    public string Provider { get; set; } = string.Empty; // "ClickUp" | "AzureDevOps" | "GitHub"
    public List<string> AcceptanceCriteria { get; set; } = [];
}
