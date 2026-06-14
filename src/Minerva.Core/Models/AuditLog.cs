namespace Minerva.Core.Models;

/// <summary>
/// The Record — append-only log of all Minerva actions, modeled after the Roman nail-driving ceremony.
/// </summary>
public class AuditLog : BaseEntity
{
    public string Action { get; set; } = string.Empty;
    public string? TargetType { get; set; }
    public string? TargetId { get; set; }
    public string? Details { get; set; }
    public bool WasSuccessful { get; set; }
    public string? ErrorMessage { get; set; }
}
