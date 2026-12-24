using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Module;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Modules;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Xunit;

namespace ACST.Domain.Tests.Features.Modules;

public sealed class ModuleServicePostgresTests : PostgresTestBase
{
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
}
