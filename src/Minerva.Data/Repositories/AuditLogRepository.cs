using Dapper;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Data.Repositories;

public class AuditLogRepository : IAuditLogService
{
    private readonly DatabaseConnection _db;

    public AuditLogRepository(DatabaseConnection db) => _db = db;

    public async Task RecordAsync(string action, string? targetType = null, string? targetId = null,
        string? details = null, bool wasSuccessful = true, string? errorMessage = null)
    {
        var log = new AuditLog
        {
            Action = action,
            TargetType = targetType,
            TargetId = targetId,
            Details = details,
            WasSuccessful = wasSuccessful,
            ErrorMessage = errorMessage
        };
        using var conn = _db.Open();
        await conn.ExecuteAsync("""
            INSERT INTO AuditLogs (Action, TargetType, TargetId, Details, WasSuccessful, ErrorMessage, CreatedUtc, UpdatedUtc)
            VALUES (@Action, @TargetType, @TargetId, @Details, @WasSuccessful, @ErrorMessage, @CreatedUtc, @UpdatedUtc)
            """, log);
    }

    public async Task<IReadOnlyList<AuditLog>> GetRecentAsync(int count = 100)
    {
        using var conn = _db.Open();
        var rows = await conn.QueryAsync<AuditLog>(
            "SELECT * FROM AuditLogs ORDER BY CreatedUtc DESC LIMIT @count", new { count });
        return rows.ToList();
    }
}
