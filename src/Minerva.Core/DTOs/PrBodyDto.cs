namespace Minerva.Core.DTOs;

public class PrBodyDto
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? TicketId { get; set; }
    public string? TicketUrl { get; set; }
}
