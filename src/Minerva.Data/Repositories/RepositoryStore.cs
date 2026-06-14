using Dapper;
using Minerva.Core.Interfaces;
using Minerva.Core.Models;

namespace Minerva.Data.Repositories;

public class RepositoryStore : IRepositoryStore
{
    private readonly DatabaseConnection _db;

    public RepositoryStore(DatabaseConnection db) => _db = db;

    public async Task<IReadOnlyList<Repository>> GetAllAsync()
    {
        using var conn = _db.Open();
        var rows = await conn.QueryAsync<Repository>("SELECT * FROM Repositories WHERE IsActive = 1 ORDER BY Name");
        return rows.ToList();
    }

    public async Task<Repository?> GetByPathAsync(string localPath)
    {
        using var conn = _db.Open();
        return await conn.QuerySingleOrDefaultAsync<Repository>(
            "SELECT * FROM Repositories WHERE LocalPath = @localPath", new { localPath });
    }

    public async Task<int> AddAsync(Repository repo)
    {
        using var conn = _db.Open();
        return await conn.ExecuteScalarAsync<int>("""
            INSERT INTO Repositories (Name, LocalPath, RemoteUrl, Provider, DefaultBranch, IsActive, LastScannedUtc, CreatedUtc, UpdatedUtc)
            VALUES (@Name, @LocalPath, @RemoteUrl, @Provider, @DefaultBranch, @IsActive, @LastScannedUtc, @CreatedUtc, @UpdatedUtc);
            SELECT last_insert_rowid();
            """, repo);
    }

    public async Task UpdateAsync(Repository repo)
    {
        repo.UpdatedUtc = DateTime.UtcNow;
        using var conn = _db.Open();
        await conn.ExecuteAsync("""
            UPDATE Repositories SET
                Name = @Name, RemoteUrl = @RemoteUrl, Provider = @Provider,
                DefaultBranch = @DefaultBranch, IsActive = @IsActive,
                LastScannedUtc = @LastScannedUtc, UpdatedUtc = @UpdatedUtc
            WHERE Id = @Id
            """, repo);
    }

    public async Task DeleteAsync(int id)
    {
        using var conn = _db.Open();
        await conn.ExecuteAsync("UPDATE Repositories SET IsActive = 0 WHERE Id = @id", new { id });
    }
}
