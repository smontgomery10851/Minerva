using Dapper;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Minerva.Data;

public class DatabaseConnection
{
    private readonly string _connectionString;
    private readonly ILogger<DatabaseConnection> _logger;

    public DatabaseConnection(string dbPath, ILogger<DatabaseConnection> logger)
    {
        _connectionString = $"Data Source={dbPath}";
        _logger = logger;
    }

    public SqliteConnection Open()
    {
        var conn = new SqliteConnection(_connectionString);
        conn.Open();
        conn.Execute("PRAGMA journal_mode=WAL; PRAGMA foreign_keys=ON;");
        return conn;
    }

    public async Task InitializeAsync()
    {
        _logger.LogInformation("Initializing Minerva database...");
        using var conn = Open();
        await MigrationRunner.RunAsync(conn);
        _logger.LogInformation("Database initialized.");
    }
}
