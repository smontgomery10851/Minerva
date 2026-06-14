using Dapper;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Data.Repositories;

public class NotificationRepository : INotificationService
{
    private readonly DatabaseConnection _db;

    public event EventHandler<Notification>? NotificationAdded;

    public NotificationRepository(DatabaseConnection db) => _db = db;

    public async Task AddAsync(Notification notification)
    {
        using var conn = _db.Open();
        notification.Id = await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Notifications (Title, Message, Level, Category, SourceId, IsRead, IsDismissed, ActionUrl, CreatedUtc, UpdatedUtc)
            VALUES (@Title, @Message, @Level, @Category, @SourceId, @IsRead, @IsDismissed, @ActionUrl, @CreatedUtc, @UpdatedUtc);
            SELECT last_insert_rowid();
            """, notification);
        NotificationAdded?.Invoke(this, notification);
    }

    public async Task<IReadOnlyList<Notification>> GetUnreadAsync()
    {
        using var conn = _db.Open();
        var rows = await conn.QueryAsync<Notification>(
            "SELECT * FROM Notifications WHERE IsRead = 0 AND IsDismissed = 0 ORDER BY CreatedUtc DESC");
        return rows.ToList();
    }

    public async Task MarkReadAsync(int notificationId)
    {
        using var conn = _db.Open();
        await conn.ExecuteAsync(
            "UPDATE Notifications SET IsRead = 1, UpdatedUtc = @now WHERE Id = @notificationId",
            new { now = DateTime.UtcNow, notificationId });
    }

    public async Task DismissAsync(int notificationId)
    {
        using var conn = _db.Open();
        await conn.ExecuteAsync(
            "UPDATE Notifications SET IsDismissed = 1, UpdatedUtc = @now WHERE Id = @notificationId",
            new { now = DateTime.UtcNow, notificationId });
    }

    public async Task DismissAllAsync()
    {
        using var conn = _db.Open();
        await conn.ExecuteAsync(
            "UPDATE Notifications SET IsDismissed = 1, UpdatedUtc = @now WHERE IsDismissed = 0",
            new { now = DateTime.UtcNow });
    }
}
