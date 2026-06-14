using Dapper;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;
using System.Text.Json;

namespace Minerva.Data.Repositories;

public class PullRequestStore : IPullRequestStore
{
    private readonly DatabaseConnection _db;

    public PullRequestStore(DatabaseConnection db) => _db = db;

    public async Task<IReadOnlyList<PullRequest>> GetOpenAsync()
    {
        using var conn = _db.Open();
        var rows = await conn.QueryAsync<PullRequestRow>(
            "SELECT * FROM PullRequests WHERE Status NOT IN (4,5) ORDER BY CreatedUtc DESC");
        return rows.Select(Map).ToList();
    }

    public async Task<PullRequest?> GetByExternalIdAsync(string externalId, string provider)
    {
        using var conn = _db.Open();
        var row = await conn.QuerySingleOrDefaultAsync<PullRequestRow>(
            "SELECT * FROM PullRequests WHERE ExternalId = @externalId AND Provider = @provider",
            new { externalId, provider });
        return row is null ? null : Map(row);
    }

    public async Task<int> UpsertAsync(PullRequest pr)
    {
        using var conn = _db.Open();
        var existing = await conn.QuerySingleOrDefaultAsync<PullRequestRow>(
            "SELECT * FROM PullRequests WHERE ExternalId = @ExternalId AND RepositoryId = @RepositoryId",
            new { pr.ExternalId, pr.RepositoryId });

        var reviewersJson = JsonSerializer.Serialize(pr.Reviewers);
        pr.UpdatedUtc = DateTime.UtcNow;

        if (existing is null)
        {
            return await conn.ExecuteScalarAsync<int>("""
                INSERT INTO PullRequests
                    (RepositoryId, ExternalId, Title, Body, SourceBranch, TargetBranch, Author, Status,
                     Url, LinkedTicketId, ReviewRequestedUtc, ReviewersJson, Provider, CreatedUtc, UpdatedUtc)
                VALUES
                    (@RepositoryId, @ExternalId, @Title, @Body, @SourceBranch, @TargetBranch, @Author, @Status,
                     @Url, @LinkedTicketId, @ReviewRequestedUtc, @ReviewersJson, @Provider, @CreatedUtc, @UpdatedUtc);
                SELECT last_insert_rowid();
                """, new
                {
                    pr.RepositoryId, pr.ExternalId, pr.Title, pr.Body, pr.SourceBranch, pr.TargetBranch,
                    pr.Author, pr.Status, pr.Url, pr.LinkedTicketId, pr.ReviewRequestedUtc,
                    ReviewersJson = reviewersJson, pr.Provider, pr.CreatedUtc, pr.UpdatedUtc
                });
        }
        else
        {
            await conn.ExecuteAsync("""
                UPDATE PullRequests SET
                    Title = @Title, Body = @Body, Status = @Status, Url = @Url,
                    LinkedTicketId = @LinkedTicketId, ReviewRequestedUtc = @ReviewRequestedUtc,
                    ReviewersJson = @ReviewersJson, MergedUtc = @MergedUtc, ClosedUtc = @ClosedUtc,
                    UpdatedUtc = @UpdatedUtc
                WHERE Id = @Id
                """, new
                {
                    pr.Title, pr.Body, pr.Status, pr.Url, pr.LinkedTicketId,
                    pr.ReviewRequestedUtc, ReviewersJson = reviewersJson,
                    pr.MergedUtc, pr.ClosedUtc, pr.UpdatedUtc, existing.Id
                });
            return existing.Id;
        }
    }

    public async Task UpdateStatusAsync(int id, PullRequestStatus status)
    {
        using var conn = _db.Open();
        await conn.ExecuteAsync(
            "UPDATE PullRequests SET Status = @status, UpdatedUtc = @now WHERE Id = @id",
            new { status, now = DateTime.UtcNow, id });
    }

    public async Task<IReadOnlyList<PullRequest>> GetByTicketIdAsync(string ticketId)
    {
        using var conn = _db.Open();
        var rows = await conn.QueryAsync<PullRequestRow>(
            "SELECT * FROM PullRequests WHERE LinkedTicketId = @ticketId ORDER BY CreatedUtc DESC",
            new { ticketId });
        return rows.Select(Map).ToList();
    }

    private static PullRequest Map(PullRequestRow r) => new()
    {
        Id = r.Id,
        RepositoryId = r.RepositoryId,
        ExternalId = r.ExternalId,
        Title = r.Title,
        Body = r.Body,
        SourceBranch = r.SourceBranch,
        TargetBranch = r.TargetBranch,
        Author = r.Author,
        Status = (PullRequestStatus)r.Status,
        Url = r.Url,
        LinkedTicketId = r.LinkedTicketId,
        MergedUtc = r.MergedUtc,
        ClosedUtc = r.ClosedUtc,
        ReviewRequestedUtc = r.ReviewRequestedUtc,
        Reviewers = string.IsNullOrEmpty(r.ReviewersJson)
            ? []
            : JsonSerializer.Deserialize<List<string>>(r.ReviewersJson) ?? [],
        CreatedUtc = r.CreatedUtc,
        UpdatedUtc = r.UpdatedUtc
    };

    private record PullRequestRow(
        int Id, int RepositoryId, string ExternalId, string Title, string? Body,
        string SourceBranch, string TargetBranch, string Author, int Status,
        string? Url, string? LinkedTicketId, string? Provider,
        DateTime? MergedUtc, DateTime? ClosedUtc, DateTime? ReviewRequestedUtc,
        string? ReviewersJson, DateTime CreatedUtc, DateTime UpdatedUtc);
}
