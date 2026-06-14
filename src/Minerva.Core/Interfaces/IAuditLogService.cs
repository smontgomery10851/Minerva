using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

/// <summary>
/// The Record — Minerva's append-only action log. Named for the Roman nail-driving ceremony.
/// </summary>
public interface IAuditLogService
{
    Task RecordAsync(string action, string? targetType = null, string? targetId = null,
        string? details = null, bool wasSuccessful = true, string? errorMessage = null);
    Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count = 100);
}
