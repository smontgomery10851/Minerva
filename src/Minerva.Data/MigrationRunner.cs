using Dapper;
using Microsoft.Data.Sqlite;

namespace Minerva.Data;

internal static class MigrationRunner
{
    public static async Task RunAsync(SqliteConnection conn)
    {
        await conn.ExecuteAsync(Schema.CreateTables);
    }
}

internal static class Schema
{
    public const string CreateTables = """
        CREATE TABLE IF NOT EXISTS Repositories (
            Id          INTEGER PRIMARY KEY AUTOINCREMENT,
            Name        TEXT NOT NULL,
            LocalPath   TEXT NOT NULL UNIQUE,
            RemoteUrl   TEXT NOT NULL DEFAULT '',
            Provider    TEXT NOT NULL DEFAULT '',
            DefaultBranch TEXT NOT NULL DEFAULT 'main',
            IsActive    INTEGER NOT NULL DEFAULT 1,
            LastScannedUtc TEXT,
            CreatedUtc  TEXT NOT NULL DEFAULT (datetime('now')),
            UpdatedUtc  TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS PullRequests (
            Id              INTEGER PRIMARY KEY AUTOINCREMENT,
            RepositoryId    INTEGER NOT NULL DEFAULT 0,
            ExternalId      TEXT NOT NULL,
            Title           TEXT NOT NULL,
            Body            TEXT,
            SourceBranch    TEXT NOT NULL,
            TargetBranch    TEXT NOT NULL,
            Author          TEXT NOT NULL,
            Status          INTEGER NOT NULL DEFAULT 0,
            Url             TEXT,
            LinkedTicketId  TEXT,
            Provider        TEXT NOT NULL DEFAULT '',
            ReviewersJson   TEXT,
            MergedUtc       TEXT,
            ClosedUtc       TEXT,
            ReviewRequestedUtc TEXT,
            CreatedUtc      TEXT NOT NULL DEFAULT (datetime('now')),
            UpdatedUtc      TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS Notifications (
            Id          INTEGER PRIMARY KEY AUTOINCREMENT,
            Title       TEXT NOT NULL,
            Message     TEXT NOT NULL,
            Level       INTEGER NOT NULL DEFAULT 0,
            Category    INTEGER NOT NULL DEFAULT 0,
            SourceId    TEXT,
            IsRead      INTEGER NOT NULL DEFAULT 0,
            IsDismissed INTEGER NOT NULL DEFAULT 0,
            ActionUrl   TEXT,
            CreatedUtc  TEXT NOT NULL DEFAULT (datetime('now')),
            UpdatedUtc  TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS AuditLogs (
            Id          INTEGER PRIMARY KEY AUTOINCREMENT,
            Action      TEXT NOT NULL,
            TargetType  TEXT,
            TargetId    TEXT,
            Details     TEXT,
            WasSuccessful INTEGER NOT NULL DEFAULT 1,
            ErrorMessage TEXT,
            CreatedUtc  TEXT NOT NULL DEFAULT (datetime('now')),
            UpdatedUtc  TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE TABLE IF NOT EXISTS AcceptanceCriteria (
            Id              INTEGER PRIMARY KEY AUTOINCREMENT,
            ClickUpTaskId   TEXT NOT NULL,
            Text            TEXT NOT NULL,
            Status          INTEGER NOT NULL DEFAULT 0,
            SortOrder       INTEGER NOT NULL DEFAULT 0,
            CreatedUtc      TEXT NOT NULL DEFAULT (datetime('now')),
            UpdatedUtc      TEXT NOT NULL DEFAULT (datetime('now'))
        );

        CREATE INDEX IF NOT EXISTS IX_Repositories_LocalPath ON Repositories(LocalPath);
        CREATE INDEX IF NOT EXISTS IX_PullRequests_RepositoryId ON PullRequests(RepositoryId);
        CREATE INDEX IF NOT EXISTS IX_PullRequests_Status ON PullRequests(Status);
        CREATE INDEX IF NOT EXISTS IX_Notifications_IsRead ON Notifications(IsRead, IsDismissed);
        CREATE INDEX IF NOT EXISTS IX_AuditLogs_CreatedUtc ON AuditLogs(CreatedUtc DESC);
        CREATE INDEX IF NOT EXISTS IX_AcceptanceCriteria_TaskId ON AcceptanceCriteria(ClickUpTaskId);
        """;
}
