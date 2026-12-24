using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    private async Task<Result<List<TblSession>>> PrepareSessionsToGenerateAsync(
        GenerateSessionsRequest request,
        TblSemester semester,
        CancellationToken cancellationToken)
    {
        var schedulesQuery = _context.TblRecurringSchedules
            .Include(r => r.Module)
            .Where(r => r.SemesterId == request.SemesterId && r.IsActive && !r.IsDeleted && (r.Module == null || !r.Module.IsDeleted));

        if (request.ModuleId.HasValue)
        {
            schedulesQuery = schedulesQuery.Where(r => r.ModuleId == request.ModuleId.Value);
        }

        var schedules = await schedulesQuery.ToListAsync(cancellationToken);
        if (schedules.Count == 0)
        {
            return Result<List<TblSession>>.NotFound("No active recurring schedules found for this semester.");
        }

        var lectureCutoffDate = semester.LectureEndDate ?? semester.EndDate;

        var holidaySet = await _context.TblHolidays
            .Where(h => !h.IsDeleted && h.HolidayDate >= semester.StartDate && h.HolidayDate <= lectureCutoffDate)
            .Select(h => h.HolidayDate)
            .ToHashSetAsync(cancellationToken);

        var existingSessionsQuery = await _context.TblSessions
            .Where(s => s.SemesterId == semester.Id && !s.IsDeleted)
            .Select(s => new { s.RecurringScheduleId, s.SessionDate })
            .ToListAsync(cancellationToken);

        var existingSessionsSet = existingSessionsQuery
            .Select(e => (e.RecurringScheduleId, e.SessionDate))
            .ToHashSet();

        // Dynamic Timezone Handling
        const string timezoneId = "Asia/Yangon";
        var localTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);

        var newSessions = new List<TblSession>();

        foreach (var schedule in schedules)
        {
            var scheduleStartDate = schedule.EffectiveStartDate.HasValue && schedule.EffectiveStartDate.Value > semester.StartDate
                ? schedule.EffectiveStartDate.Value
                : semester.StartDate;

            var scheduleEndDate = schedule.EffectiveEndDate.HasValue && schedule.EffectiveEndDate.Value < lectureCutoffDate
                ? schedule.EffectiveEndDate.Value
                : lectureCutoffDate;

            if (scheduleStartDate > scheduleEndDate)
            {
                continue;
            }

            var daysToAdd = ((int)schedule.DayOfWeek - (int)scheduleStartDate.DayOfWeek + 7) % 7;
            var firstDate = scheduleStartDate.AddDays(daysToAdd);

            for (var date = firstDate; date <= scheduleEndDate; date = date.AddDays(7))
            {
                if (existingSessionsSet.Contains((schedule.Id, date)))
                {
                    continue;
                }

                var status = holidaySet.Contains(date) ? "Holiday" : "Not Marked";

                var startDateTimeLocal = new DateTime(date.Year, date.Month, date.Day, schedule.StartTime.Hour, schedule.StartTime.Minute, schedule.StartTime.Second);
                var endDateTimeLocal = new DateTime(date.Year, date.Month, date.Day, schedule.EndTime.Hour, schedule.EndTime.Minute, schedule.EndTime.Second);

                var startUtc = TimeZoneInfo.ConvertTimeToUtc(startDateTimeLocal, localTimeZone);
                var endUtc = TimeZoneInfo.ConvertTimeToUtc(endDateTimeLocal, localTimeZone);

                newSessions.Add(new TblSession
                {
                    RecurringScheduleId = schedule.Id,
                    ModuleId = schedule.ModuleId,
                    SemesterId = semester.Id,
                    SessionDate = date,
                    StartDatetime = startUtc,
                    EndDatetime = endUtc,
                    Status = status,
                    MagicLinkToken = Guid.NewGuid(),
                    GoogleEventId = null,
                    UserId = semester.UserId,
                    IsDeleted = false
                });
            }
        }

        return Result<List<TblSession>>.Success(newSessions);
    }
}
