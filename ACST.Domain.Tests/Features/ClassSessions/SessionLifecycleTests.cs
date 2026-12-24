using System.ComponentModel.DataAnnotations;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;
using ACST.Domain.DTOs.Holiday;
using ACST.Domain.DTOs.Module;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.DTOs.Semester;
using ACST.Domain.Features.Analytics;
using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Holidays;
using ACST.Domain.Features.Modules;
using ACST.Domain.Features.RecurringSchedules;
using ACST.Domain.Features.Semesters;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.ClassSessions;

public sealed class SessionLifecycleTests : IAsyncLifetime
{
    // The class meets three days from now, so no test depends on the time of day.
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(6.5));
    private static readonly DateOnly Next = Today.AddDays(3);
    private static readonly short OldDay = (short)Next.DayOfWeek;
    private static readonly short NewDay = (short)Next.AddDays(1).DayOfWeek;

    private readonly AppDbContext _context = new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)).Options);
    private readonly ClassSessionService _sessions;
    private readonly ModuleService _modules;
    private readonly RecurringScheduleService _schedules;
    private readonly HolidayService _holidays;
    private readonly SemesterService _semesters;
    private long _semesterId;
    private long _moduleId;
    private long _scheduleId;

    public SessionLifecycleTests()
    {
        var user = TestUser.Accessor(1);
        var calendar = new DisabledGoogleCalendarService(NullLogger<DisabledGoogleCalendarService>.Instance);
        _sessions = new ClassSessionService(_context, calendar, NullLogger<ClassSessionService>.Instance, httpContextAccessor: user);
        _modules = new ModuleService(_context, calendar, _sessions, user);
        _schedules = new RecurringScheduleService(_context, _sessions, calendar, user);
        _holidays = new HolidayService(_context, calendar);
        _semesters = new SemesterService(_context, calendar, user);
    }

    // Creates sessions on Next -21, -14, -7, 0, +7, +14 and +21 days.
    public async Task InitializeAsync()
    {
        _semesterId = (await _semesters.CreateSemesterAsync(new CreateSemesterRequest { Name = "S", StartDate = Next.AddDays(-21), EndDate = Next.AddDays(22) })).Data!.Id;
        var module = await _modules.CreateModuleAsync(new CreateModuleRequest
        {
            Name = "M",
            ModuleCode = "M",
            SemesterId = _semesterId,
            GenerateSessions = true,
            Schedules = [new CreateRecurringScheduleRequest { DayOfWeek = OldDay, StartTime = new(9, 0), EndTime = new(10, 0) }]
        });
        _moduleId = module.Data!.Id;
        _scheduleId = module.Data.Schedules.Single().Id;
    }

    public Task DisposeAsync() => _context.DisposeAsync().AsTask();

    private Task<List<TblSession>> ActiveAsync() => _context.TblSessions.AsNoTracking().Where(s => !s.IsDeleted).OrderBy(s => s.SessionDate).ToListAsync();

    private async Task<long> IdOnAsync(DateOnly date) => (await ActiveAsync()).Single(s => s.SessionDate == date).Id;

    private Task GenerateAsync() => _sessions.GenerateSessionsAsync(new GenerateSessionsRequest { SemesterId = _semesterId });

    private async Task MoveAsync(DateOnly from, DateOnly to)
    {
        var start = to.ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc);
        var result = await _sessions.UpdateSessionAsync(await IdOnAsync(from), new UpdateClassSessionRequest
        {
            ModuleId = _moduleId,
            SessionDate = to,
            StartDatetime = start,
            EndDatetime = start.AddHours(1),
            Status = "Not Marked"
        });
        Assert.True(result.IsSuccess, result.Message);
    }

    private async Task SaveScheduleAsync(short dayOfWeek, bool throughModuleForm)
    {
        var schedule = new UpdateRecurringScheduleRequest { Id = _scheduleId, DayOfWeek = dayOfWeek, StartTime = new(9, 0), EndTime = new(10, 0) };
        if (throughModuleForm)
        {
            var module = await _modules.UpdateModuleAsync(_moduleId, new UpdateModuleRequest { Name = "M", ModuleCode = "M", SemesterId = _semesterId, Schedules = [schedule] });
            Assert.True(module.IsSuccess, module.Message);
            return;
        }

        var result = await _schedules.UpdateScheduleAsync(_scheduleId, schedule);
        Assert.True(result.IsSuccess, result.Message);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Generate_AfterUserDeletesSession_DoesNotBringItBack()
    {
        // Arrange
        await _sessions.DeleteSessionAsync(await IdOnAsync(Next));

        // Act
        await GenerateAsync();

        // Assert
        var dates = (await ActiveAsync()).Select(s => s.SessionDate).ToList();
        Assert.Equal(6, dates.Count);
        Assert.DoesNotContain(Next, dates);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Generate_AfterUserMovesSession_DoesNotCreateTheOldDateAgain()
    {
        // Arrange
        await MoveAsync(Next, Next.AddDays(2));

        // Act
        await GenerateAsync();

        // Assert
        var dates = (await ActiveAsync()).Select(s => s.SessionDate).ToList();
        Assert.Equal(7, dates.Count);
        Assert.DoesNotContain(Next, dates);
        Assert.Contains(Next.AddDays(2), dates);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Generate_AfterSemesterStartsEarlier_FillsTheNewPastDates()
    {
        // Arrange
        await _semesters.UpdateSemesterAsync(_semesterId, new UpdateSemesterRequest { Name = "S", StartDate = Next.AddDays(-28), EndDate = Next.AddDays(22) });

        // Act
        await GenerateAsync();

        // Assert
        Assert.Contains(Next.AddDays(-28), (await ActiveAsync()).Select(s => s.SessionDate));
    }

    [Theory]
    [Trait("Category", "critical-path")]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangeWeekday_MovesOnlyFutureUnmarkedSessions(bool throughModuleForm)
    {
        // Arrange
        await _sessions.UpdateSessionStatusAsync(await IdOnAsync(Next.AddDays(7)), new UpdateSessionStatusRequest { Status = "Present" });

        // Act
        await SaveScheduleAsync(NewDay, throughModuleForm);
        await GenerateAsync();

        // Assert
        DateOnly[] expected =
        [
            Next.AddDays(-21), Next.AddDays(-14), Next.AddDays(-7),
            Next.AddDays(1), Next.AddDays(7), Next.AddDays(8), Next.AddDays(15), Next.AddDays(22)
        ];
        Assert.Equal(expected, (await ActiveAsync()).Select(s => s.SessionDate));
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task SaveModule_WithoutScheduleChange_KeepsManualSessionEdits()
    {
        // Arrange
        await MoveAsync(Next, Next.AddDays(2));
        var before = (await ActiveAsync()).Select(s => (s.Id, s.SessionDate)).ToList();

        // Act
        await SaveScheduleAsync(OldDay, throughModuleForm: true);

        // Assert
        Assert.Equal(before, (await ActiveAsync()).Select(s => (s.Id, s.SessionDate)));
    }

    [Theory]
    [Trait("Category", "critical-path")]
    [InlineData("Not Marked", "Holiday", "Not Marked")]
    [InlineData("Present", "Present", "Present")]
    [InlineData("Absent", "Absent", "Absent")]
    [InlineData("Cancelled", "Cancelled", "Cancelled")]
    public async Task Holiday_CreateThenDelete_ChangesOnlyUnmarkedSessions(string status, string duringHoliday, string afterDelete)
    {
        // Arrange
        var id = await IdOnAsync(Next);
        await _sessions.UpdateSessionStatusAsync(id, new UpdateSessionStatusRequest { Status = status });

        // Act
        var holiday = await _holidays.CreateHolidayAsync(new CreateHolidayRequest { Name = "H", HolidayDate = Next });
        var during = await ActiveAsync();
        await _holidays.DeleteHolidayAsync(holiday.Data!.Id);
        var after = await ActiveAsync();

        // Assert
        Assert.Equal(duringHoliday, during.Single(s => s.Id == id).Status);
        Assert.All(during.Where(s => s.Id != id), s => Assert.Equal("Not Marked", s.Status));
        Assert.Equal(afterDelete, after.Single(s => s.Id == id).Status);
    }

    [Theory]
    [Trait("Category", "boundary")]
    [InlineData(366, true)]
    [InlineData(367, false)]
    public async Task Semester_LengthLimit_AppliesToCreateAndUpdate(int days, bool isAccepted)
    {
        // Arrange
        var start = new DateOnly(2026, 1, 1);

        // Act
        var create = await _semesters.CreateSemesterAsync(new CreateSemesterRequest { Name = "Long", StartDate = start, EndDate = start.AddDays(days) });
        var update = await _semesters.UpdateSemesterAsync(_semesterId, new UpdateSemesterRequest { Name = "S", StartDate = start, EndDate = start.AddDays(days) });

        // Assert
        Assert.Equal(isAccepted, create.IsSuccess);
        Assert.Equal(isAccepted, update.IsSuccess);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Dashboard_WarnsOnlyAfterSomethingIsMarked()
    {
        // Arrange
        var analytics = new AnalyticsService(_context, TestUser.Accessor(1));

        // Act
        var unmarked = await analytics.GetDashboardSummaryAsync(_semesterId);
        await _sessions.UpdateSessionStatusAsync(await IdOnAsync(Next.AddDays(-7)), new UpdateSessionStatusRequest { Status = "Absent" });
        var absent = await analytics.GetDashboardSummaryAsync(_semesterId);

        // Assert
        Assert.Empty(unmarked.Data!.Warnings);
        Assert.Single(absent.Data!.Warnings);
    }

    [Theory]
    [Trait("Category", "negative")]
    [InlineData("Not Marked", true)]
    [InlineData("Holiday", true)]
    [InlineData("Late", false)]
    public void Status_UnknownValue_FailsValidation(string status, bool isValid)
    {
        // Arrange
        object[] requests =
        [
            new UpdateSessionStatusRequest { Status = status },
            new BulkUpdateSessionStatusRequest { Status = status },
            new UpdateClassSessionRequest { Status = status }
        ];

        // Act
        var results = requests.Select(request => Validator.TryValidateObject(request, new ValidationContext(request), null, validateAllProperties: true));

        // Assert
        Assert.All(results, result => Assert.Equal(isValid, result));
    }
}
