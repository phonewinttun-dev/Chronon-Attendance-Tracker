using ACST.Database.ApplicationDbContextModels.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using Xunit;

namespace ACST.Domain.Tests;

// InMemory ignores transactions, so only a real Postgres can catch a retry-strategy conflict.
public sealed class PostgresFactAttribute : FactAttribute
{
    public static readonly string? Server = Environment.GetEnvironmentVariable("CHRONON_TEST_PG");

    public PostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(Server))
        {
            Skip = "Set CHRONON_TEST_PG to a throwaway Postgres server.";
        }
    }
}

public abstract class PostgresTestBase : IAsyncLifetime
{
    private readonly string _dbName = $"chronon_test_{Guid.NewGuid():N}";
    private string _cs = "";
    protected int _userId;
    protected long _semesterId;

    public async Task InitializeAsync()
    {
        await ExecAsync(PostgresFactAttribute.Server!, $"CREATE DATABASE {_dbName}");
        _cs = new NpgsqlConnectionStringBuilder(PostgresFactAttribute.Server) { Database = _dbName, Pooling = false }.ConnectionString;
        await ExecAsync(_cs, await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "db.sql")));
        await using var db = Db();
        var user = new TblUser { Email = "o@x.y", IsEmailVerified = true };
        db.Add(user);
        await db.SaveChangesAsync();
        var semester = new TblSemester { Name = "S", StartDate = new(2026, 1, 5), EndDate = new(2026, 2, 1), UserId = user.UserId };
        db.Add(semester);
        await db.SaveChangesAsync();
        (_userId, _semesterId) = (user.UserId, semester.Id);
    }

    public Task DisposeAsync() => ExecAsync(PostgresFactAttribute.Server!, $"DROP DATABASE IF EXISTS {_dbName} WITH (FORCE)");

    private static async Task ExecAsync(string cs, string sql)
    {
        await using var connection = new NpgsqlConnection(cs);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    // Same retry options as FeatureManager.AddDomain.
    protected AppDbContext Db(params IInterceptor[] interceptors) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(_cs, o => o.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null))
        .AddInterceptors(interceptors).Options);

    protected sealed class FailOnce(Exception error, int onSave = 1) : SaveChangesInterceptor
    {
        private int _saves;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e, int result, CancellationToken ct = default) =>
            ++_saves == onSave ? throw error : ValueTask.FromResult(result);
    }
}
