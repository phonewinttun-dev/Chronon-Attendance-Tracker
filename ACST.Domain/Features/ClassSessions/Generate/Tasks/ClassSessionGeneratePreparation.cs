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

        var scheduleIds = schedules.Select(s => s.Id).ToList();

        // A session the user deleted still fills its slot, so it does not come back.
        var existingSlots = await _context.TblSessions
            .Where(s => scheduleIds.Contains(s.RecurringScheduleId) && (!s.IsDeleted || s.DeletedByUser))
            .Select(s => new { s.RecurringScheduleId, s.ScheduledDate })
            .ToListAsync(cancellationToken);

        var existingDatesBySchedule = existingSlots.ToLookup(s => s.RecurringScheduleId, s => s.ScheduledDate);

        // Dynamic Timezone Handling
        const string timezoneId = "Asia/Yangon";
        var localTimeZone = TimeZoneInfo.FindSystemTimeZoneById(timezoneId);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, localTimeZone));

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

            // After a class moved to another weekday, its past stays as it was. Do not invent past sessions on the new day.
            var existingDates = existingDatesBySchedule[schedule.Id].ToHashSet();
            if (scheduleStartDate < today && existingDates.Any(d => d < today && (int)d.DayOfWeek != schedule.DayOfWeek))
            {
                scheduleStartDate = today;
            }

            var daysToAdd = ((int)schedule.DayOfWeek - (int)scheduleStartDate.DayOfWeek + 7) % 7;
            var firstDate = scheduleStartDate.AddDays(daysToAdd);

            for (var date = firstDate; date <= scheduleEndDate; date = date.AddDays(7))
            {
                if (existingDates.Contains(date))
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
                    ScheduledDate = date,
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
