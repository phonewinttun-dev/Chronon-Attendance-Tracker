using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;
using ACST.Domain.DTOs.Module;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Modules;
using ACST.Domain.Features.RecurringSchedules;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.Ownership;

public class ParentOwnershipTests
{
    private const int Owner = 1, Attacker = 2, Admin = 9;
    private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
    private readonly DisabledGoogleCalendarService _calendar = new(NullLogger<DisabledGoogleCalendarService>.Instance);
    private readonly TblSemester _ownerSemester, _attackerSemester;
    private readonly TblModule _ownerModule, _attackerModule;
    private readonly TblSession _attackerSession;

    public ParentOwnershipTests()
    {
        (_ownerSemester, _ownerModule, _) = Seed(Owner);
        (_attackerSemester, _attackerModule, _attackerSession) = Seed(Attacker);
    }

    private (TblSemester, TblModule, TblSession) Seed(int userId)
    {
        var semester = new TblSemester { Name = $"S{userId}", StartDate = new(2026, 1, 5), EndDate = new(2026, 2, 1), UserId = userId };
        var module = new TblModule { Name = $"M{userId}", ModuleCode = "C", Semester = semester, UserId = userId };
        var schedule = new TblRecurringSchedule { Module = module, Semester = semester, DayOfWeek = 1, StartTime = new(9, 0), EndTime = new(10, 0), IsActive = true, UserId = userId };
        var session = new TblSession { Module = module, Semester = semester, RecurringSchedule = schedule, SessionDate = new(2026, 1, 5), Status = "Not Marked", MagicLinkToken = Guid.NewGuid(), UserId = userId };
        _db.Add(session);
        _db.SaveChanges();
        return (semester, module, session);
    }

    private ClassSessionService Sessions(int user, string role = "User") =>
        new(_db, _calendar, NullLogger<ClassSessionService>.Instance, httpContextAccessor: TestUser.Accessor(user, role));
    private ModuleService Modules(int user, string role = "User") =>
        new(_db, _calendar, Sessions(user, role), TestUser.Accessor(user, role));
    private RecurringScheduleService Schedules(int user) =>
        new(_db, Sessions(user), _calendar, TestUser.Accessor(user));

    private static CreateRecurringScheduleRequest Tuesday => new() { DayOfWeek = 2, StartTime = new(9, 0), EndTime = new(10, 0), GenerateSessions = false };
    private static CreateModuleRequest NewModule(long semesterId) => new() { Name = "New", ModuleCode = "NEW", SemesterId = semesterId, Schedules = [Tuesday], GenerateSessions = true };

    [Fact]
    public async Task GenerateSessionsAsync_ForeignSemester_ReturnsNotFoundAndWritesNothing()
    {
        // Arrange
        var service = Sessions(Attacker);
        var sessionCount = await _db.TblSessions.CountAsync();

        // Act
        var result = await service.GenerateSessionsAsync(new GenerateSessionsRequest { SemesterId = _ownerSemester.Id });

        // Assert
        Assert.Equal(ErrorType.NotFound, result.ErrorType);
        Assert.Equal("Semester not found.", result.Message);
        Assert.Equal(sessionCount, await _db.TblSessions.CountAsync());
    }

    [Fact]
    public async Task CreateModuleAsync_ForeignSemester_Fails()
    {
        // Arrange
        var service = Modules(Attacker);

        // Act
        var result = await service.CreateModuleAsync(NewModule(_ownerSemester.Id));

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(1, await _db.TblModules.CountAsync(m => m.SemesterId == _ownerSemester.Id));
    }

    [Fact]
    public async Task UpdateModuleAsync_MoveToForeignSemester_Fails()
    {
        // Arrange
        var request = new UpdateModuleRequest { Name = "Moved", ModuleCode = "MOVED", SemesterId = _ownerSemester.Id };

        // Act
        var result = await Modules(Attacker).UpdateModuleAsync(_attackerModule.Id, request);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(1, await _db.TblModules.CountAsync(m => m.SemesterId == _ownerSemester.Id));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task CreateScheduleAsync_ForeignParent_Fails(bool foreignModule, bool foreignSemester)
    {
        // Arrange
        var moduleId = foreignModule ? _ownerModule.Id : _attackerModule.Id;
        var semesterId = foreignSemester ? _ownerSemester.Id : _attackerSemester.Id;
        var scheduleCount = await _db.TblRecurringSchedules.CountAsync();

        // Act
        var result = await Schedules(Attacker).CreateScheduleAsync(moduleId, semesterId, Tuesday);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(scheduleCount, await _db.TblRecurringSchedules.CountAsync());
    }

    [Fact]
    public async Task UpdateSessionAsync_MoveToForeignModule_Fails()
    {
        // Arrange
        var request = new UpdateClassSessionRequest { ModuleId = _ownerModule.Id, SessionDate = new(2026, 1, 5), Status = "Present" };

        // Act
        var result = await Sessions(Attacker).UpdateSessionAsync(_attackerSession.Id, request);

        // Assert
        Assert.True(result.IsFailure);
        var saved = await _db.TblSessions.AsNoTracking().FirstAsync(s => s.Id == _attackerSession.Id);
        Assert.Equal(_attackerModule.Id, saved.ModuleId);
    }

    [Theory]
    [InlineData(Owner, "User")]
    [InlineData(Admin, "Admin")]
    public async Task CreateModuleAsync_AllowedCaller_GivesEveryRowToSemesterOwner(int callerId, string role)
    {
        // Arrange
        var service = Modules(callerId, role);

        // Act
        var result = await service.CreateModuleAsync(NewModule(_ownerSemester.Id));

        // Assert
        Assert.True(result.IsSuccess, result.Message);
        var module = await _db.TblModules.FirstAsync(m => m.Name == "New");
        var schedules = await _db.TblRecurringSchedules.Where(s => s.ModuleId == module.Id).ToListAsync();
        var sessions = await _db.TblSessions.Where(s => s.ModuleId == module.Id).ToListAsync();
        Assert.Equal(Owner, module.UserId);
        Assert.Equal(Owner, Assert.Single(schedules).UserId);
        Assert.NotEmpty(sessions);
        Assert.All(sessions, session => Assert.Equal(Owner, session.UserId));
    }

    [Fact]
    public async Task DeleteScheduleAsync_ScheduleAddedByModuleUpdate_SucceedsForOwner()
    {
        // Arrange
        var updated = await Modules(Owner).UpdateModuleAsync(_ownerModule.Id, new UpdateModuleRequest
        {
            Name = "M1",
            ModuleCode = "C",
            SemesterId = _ownerSemester.Id,
            Schedules = [new UpdateRecurringScheduleRequest { DayOfWeek = 3, StartTime = new(9, 0), EndTime = new(10, 0) }]
        });
        Assert.True(updated.IsSuccess, updated.Message);
        var schedule = await _db.TblRecurringSchedules.FirstAsync(s => s.ModuleId == _ownerModule.Id && s.DayOfWeek == 3);

        // Act
        var result = await Schedules(Owner).DeleteScheduleAsync(schedule.Id);

        // Assert
        Assert.True(result.IsSuccess, result.Message);
    }
}
