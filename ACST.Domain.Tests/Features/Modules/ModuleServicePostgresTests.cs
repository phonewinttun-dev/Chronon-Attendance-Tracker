using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Module;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Modules;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace ACST.Domain.Tests.Features.Modules;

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

public sealed class ModuleServicePostgresTests : IAsyncLifetime
{
    private readonly string _dbName = $"chronon_test_{Guid.NewGuid():N}";
    private string _cs = "";
    private int _userId;
    private long _semesterId;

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
    private AppDbContext Db(params IInterceptor[] interceptors) => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseNpgsql(_cs, o => o.EnableRetryOnFailure(3, TimeSpan.FromSeconds(5), null))
        .AddInterceptors(interceptors).Options);

    private ModuleService Service(AppDbContext db)
    {
        var calendar = new DisabledGoogleCalendarService(NullLogger<DisabledGoogleCalendarService>.Instance);
        var user = TestUser.Accessor(_userId);
        return new(db, calendar, new ClassSessionService(db, calendar, NullLogger<ClassSessionService>.Instance, httpContextAccessor: user), user);
    }

    private CreateModuleRequest Request => new()
    {
        Name = "M",
        ModuleCode = "M",
        SemesterId = _semesterId,
        GenerateSessions = true,
        Schedules = [new CreateRecurringScheduleRequest { DayOfWeek = 1, StartTime = new(9, 0), EndTime = new(10, 0) }]
    };

    [PostgresFact]
    public async Task CreateModuleAsync_WithRetryStrategy_SavesModuleAndSessions()
    {
        // Arrange
        await using var db = Db();

        // Act
        var result = await Service(db).CreateModuleAsync(Request);

        // Assert
        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(1, await db.TblModules.CountAsync());
        Assert.Equal(4, await db.TblSessions.CountAsync());
    }

    [PostgresFact]
    public async Task UpdateModuleAsync_WithRetryStrategy_SavesModuleAndNewSchedule()
    {
        // Arrange
        await using var db = Db();
        var module = new TblModule { Name = "Old", ModuleCode = "OLD", SemesterId = _semesterId, UserId = _userId };
        db.Add(module);
        await db.SaveChangesAsync();
        var request = new UpdateModuleRequest
        {
            Name = "Renamed",
            ModuleCode = "NEW",
            SemesterId = _semesterId,
            Schedules = [new UpdateRecurringScheduleRequest { DayOfWeek = 1, StartTime = new(9, 0), EndTime = new(10, 0) }]
        };

        // Act
        var result = await Service(db).UpdateModuleAsync(module.Id, request);

        // Assert
        Assert.True(result.IsSuccess, result.Message);
        await using var check = Db();
        Assert.Equal("Renamed", (await check.TblModules.FirstAsync()).Name);
        Assert.Equal(4, await check.TblSessions.CountAsync());
    }

    [PostgresFact]
    public async Task CreateModuleAsync_TransientFailureOnFirstSave_RetriesWithoutDuplicates()
    {
        // Arrange
        await using var db = Db(new FailOnce(new NpgsqlException("transient", new TimeoutException())));

        // Act
        var result = await Service(db).CreateModuleAsync(Request);

        // Assert
        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(1, await db.TblModules.CountAsync());
        Assert.Equal(1, await db.TblRecurringSchedules.CountAsync());
    }

    [PostgresFact]
    public async Task CreateModuleAsync_SessionGenerationFails_RollsBackEverything()
    {
        // Arrange
        await using var db = Db(new FailOnce(new InvalidOperationException("boom"), onSave: 3));

        // Act
        var result = await Service(db).CreateModuleAsync(Request);

        // Assert
        Assert.Equal(ErrorType.SystemError, result.ErrorType);
        await using var check = Db();
        Assert.Equal(0, await check.TblModules.CountAsync());
        Assert.Equal(0, await check.TblRecurringSchedules.CountAsync());
    }

    private sealed class FailOnce(Exception error, int onSave = 1) : SaveChangesInterceptor
    {
        private int _saves;
        public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData e, int result, CancellationToken ct = default) =>
            ++_saves == onSave ? throw error : ValueTask.FromResult(result);
    }
}
