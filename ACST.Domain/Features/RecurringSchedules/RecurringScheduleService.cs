using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;

using ACST.Domain.Features.ClassSessions;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.DTOs.ClassSession;

using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace ACST.Domain.Features.RecurringSchedules;

public sealed class RecurringScheduleService : IRecurringScheduleService
{
    private readonly AppDbContext _context;
    private readonly IClassSessionService _classSessionService;
    private readonly IGoogleCalendarService _googleCalendarService;
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public RecurringScheduleService(
        AppDbContext context, 
        IClassSessionService classSessionService, 
        IGoogleCalendarService googleCalendarService,
        IHttpContextAccessor? httpContextAccessor = null)
    {
        _context = context;
        _classSessionService = classSessionService;
        _googleCalendarService = googleCalendarService;
        _httpContextAccessor = httpContextAccessor;
    }

    private int? CurrentUserId
    {
        get
        {
            var claim = _httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out var userId) ? userId : null;
        }
    }

    private bool IsAdmin => _httpContextAccessor?.HttpContext?.User?.IsInRole("Admin") ?? false;

    private bool CanAccess(int? ownerId)
    {
        if (_httpContextAccessor?.HttpContext == null || IsAdmin) return true;
        return CurrentUserId.HasValue && ownerId == CurrentUserId.Value;
    }

    #region Get schedules by module
    public async Task<Result<IEnumerable<RecurringScheduleDto>>> GetSchedulesByModuleAsync(long moduleId, CancellationToken cancellationToken = default)
    {
        try
        {
            var query = _context.TblRecurringSchedules
                .Include(r => r.Module)
                .Include(r => r.Semester)
                .AsNoTracking()
                .Where(r => r.ModuleId == moduleId && !r.IsDeleted);

            if (_httpContextAccessor?.HttpContext != null && !IsAdmin)
            {
                if (CurrentUserId.HasValue)
                {
                    query = query.Where(r => r.UserId == CurrentUserId.Value);
                }
                else
                {
                    return Result<IEnumerable<RecurringScheduleDto>>.Failure("Unauthorized access.");
                }
            }

            var schedules = await query
                .Select(r => new RecurringScheduleDto
                {
                    Id = r.Id,
                    ModuleId = r.ModuleId,
                    ModuleName = r.Module.Name,
                    SemesterId = r.SemesterId,
                    SemesterName = r.Semester.Name,
                    DayOfWeek = r.DayOfWeek,
                    StartTime = r.StartTime,
                    EndTime = r.EndTime,
                    EffectiveStartDate = r.EffectiveStartDate,
                    EffectiveEndDate = r.EffectiveEndDate,
                    IsActive = r.IsActive,
                    CreatedAt = r.CreatedAt,
                    UpdatedAt = r.UpdatedAt
                })
                .ToListAsync();

            return Result<IEnumerable<RecurringScheduleDto>>.Success(schedules);
        }
        catch (Exception ex)
        {
            return Result<IEnumerable<RecurringScheduleDto>>.Failure($"Failed to retrieve recurring schedules: {ex.Message}");
        }
    }
    #endregion

    #region Create schedule
    public async Task<Result<RecurringScheduleDto>> CreateScheduleAsync(long moduleId, long semesterId, CreateRecurringScheduleRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var module = await _context.TblModules
                .AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == moduleId && !m.IsDeleted, cancellationToken);
            if (module is null || !CanAccess(module.UserId))
            {
                return Result<RecurringScheduleDto>.Failure("Module not found.");
            }

            var semester = await _context.TblSemesters.FirstOrDefaultAsync(s => s.Id == semesterId && !s.IsDeleted, cancellationToken);
            if (semester is null || semester.UserId != module.UserId)
            {
                return Result<RecurringScheduleDto>.Failure("Semester not found.");
            }

            if (request.StartTime >= request.EndTime)
            {
                return Result<RecurringScheduleDto>.Failure("Start time must be before end time.");
            }

            if (request.EffectiveStartDate.HasValue && request.EffectiveEndDate.HasValue && request.EffectiveStartDate.Value > request.EffectiveEndDate.Value)
            {
                return Result<RecurringScheduleDto>.Failure("Effective start date must be on or before effective end date.");
            }

            if (request.EffectiveStartDate.HasValue && request.EffectiveStartDate.Value < semester.StartDate)
            {
                return Result<RecurringScheduleDto>.Failure("Effective start date cannot be before semester start date.");
            }

            if (request.EffectiveEndDate.HasValue && request.EffectiveEndDate.Value > semester.EndDate)
            {
                return Result<RecurringScheduleDto>.Failure("Effective end date cannot be after semester end date.");
            }

            var schedule = new TblRecurringSchedule
            {
                ModuleId = moduleId,
                SemesterId = semesterId,
                DayOfWeek = request.DayOfWeek,
                StartTime = request.StartTime,
                EndTime = request.EndTime,
                EffectiveStartDate = request.EffectiveStartDate,
                EffectiveEndDate = request.EffectiveEndDate,
                IsActive = true,
                UserId = module.UserId,
                IsDeleted = false
            };

            _context.TblRecurringSchedules.Add(schedule);
            await _context.SaveChangesAsync(cancellationToken);

            if (request.GenerateSessions)
            {
                await _classSessionService.GenerateSessionsAsync(new GenerateSessionsRequest
                {
                    SemesterId = semesterId,
                    ModuleId = moduleId,
                    SyncWithGoogleCalendar = request.SyncWithGoogleCalendar
                }, cancellationToken);
            }

            var created = await _context.TblRecurringSchedules
                .Include(r => r.Module)
                .Include(r => r.Semester)
                .FirstAsync(r => r.Id == schedule.Id, cancellationToken);

            return Result<RecurringScheduleDto>.Success(new RecurringScheduleDto
            {
                Id = created.Id,
                ModuleId = created.ModuleId,
                ModuleName = created.Module.Name,
                SemesterId = created.SemesterId,
                SemesterName = created.Semester.Name,
                DayOfWeek = created.DayOfWeek,
                StartTime = created.StartTime,
                EndTime = created.EndTime,
                EffectiveStartDate = created.EffectiveStartDate,
                EffectiveEndDate = created.EffectiveEndDate,
                IsActive = created.IsActive,
                CreatedAt = created.CreatedAt,
                UpdatedAt = created.UpdatedAt
            }, "Recurring schedule created successfully.");
        }
        catch (Exception ex)
        {
            return Result<RecurringScheduleDto>.Failure($"Failed to create recurring schedule: {ex.Message}");
        }
    }
    #endregion

    #region Update schedule
    public async Task<Result<RecurringScheduleDto>> UpdateScheduleAsync(long id, UpdateRecurringScheduleRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            // A retrying execution strategy only accepts a transaction that it can replay as a whole.
            return await _context.Database.CreateExecutionStrategy().ExecuteAsync(
                token => UpdateScheduleInTransactionAsync(id, request, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            return Result<RecurringScheduleDto>.Failure($"Failed to update recurring schedule: {ex.Message}");
        }
    }

    private async Task<Result<RecurringScheduleDto>> UpdateScheduleInTransactionAsync(long id, UpdateRecurringScheduleRequest request, CancellationToken cancellationToken)
    {
        // A retry must not save entities still tracked from the failed attempt.
        _context.ChangeTracker.Clear();

        // Returning without a commit rolls back when the transaction is disposed.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var schedule = await _context.TblRecurringSchedules
            .Include(r => r.Module)
            .Include(r => r.Semester)
            .FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted, cancellationToken);

        if (schedule == null || !CanAccess(schedule.UserId))
        {
            return Result<RecurringScheduleDto>.Failure("Recurring schedule not found.");
        }

        if (request.StartTime >= request.EndTime)
        {
            return Result<RecurringScheduleDto>.Failure("Start time must be before end time.");
        }

        if (request.EffectiveStartDate.HasValue && request.EffectiveEndDate.HasValue && request.EffectiveStartDate.Value > request.EffectiveEndDate.Value)
        {
            return Result<RecurringScheduleDto>.Failure("Effective start date must be on or before effective end date.");
        }

        if (request.EffectiveStartDate.HasValue && request.EffectiveStartDate.Value < schedule.Semester.StartDate)
        {
            return Result<RecurringScheduleDto>.Failure("Effective start date cannot be before semester start date.");
        }

        if (request.EffectiveEndDate.HasValue && request.EffectiveEndDate.Value > schedule.Semester.EndDate)
        {
            return Result<RecurringScheduleDto>.Failure("Effective end date cannot be after semester end date.");
        }

        var isChanged = schedule.DayOfWeek != request.DayOfWeek || schedule.StartTime != request.StartTime || schedule.EndTime != request.EndTime ||
            schedule.EffectiveStartDate != request.EffectiveStartDate || schedule.EffectiveEndDate != request.EffectiveEndDate;

        schedule.DayOfWeek = request.DayOfWeek;
        schedule.StartTime = request.StartTime;
        schedule.EndTime = request.EndTime;
        schedule.EffectiveStartDate = request.EffectiveStartDate;
        schedule.EffectiveEndDate = request.EffectiveEndDate;
        schedule.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        if (isChanged)
        {
            var rebuild = await _classSessionService.RebuildFutureSessionsAsync(schedule.SemesterId, schedule.ModuleId, [schedule.Id], cancellationToken);

            if (rebuild.IsFailure)
            {
                return Result<RecurringScheduleDto>.Failure(rebuild.Message, rebuild.ErrorType);
            }
        }

        await transaction.CommitAsync(cancellationToken);

        return Result<RecurringScheduleDto>.Success(new RecurringScheduleDto
        {
            Id = schedule.Id,
            ModuleId = schedule.ModuleId,
            ModuleName = schedule.Module.Name,
            SemesterId = schedule.SemesterId,
            SemesterName = schedule.Semester.Name,
            DayOfWeek = schedule.DayOfWeek,
            StartTime = schedule.StartTime,
            EndTime = schedule.EndTime,
            EffectiveStartDate = schedule.EffectiveStartDate,
            EffectiveEndDate = schedule.EffectiveEndDate,
            IsActive = schedule.IsActive,
            CreatedAt = schedule.CreatedAt,
            UpdatedAt = schedule.UpdatedAt
        }, "Recurring schedule updated successfully.");
    }
    #endregion

    #region Delete Schedule
    public async Task<Result> DeleteScheduleAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var schedule = await _context.TblRecurringSchedules.FirstOrDefaultAsync(r => r.Id == id && !r.IsDeleted);
            if (schedule == null || !CanAccess(schedule.UserId)) return Result.Failure("Recurring schedule not found.");

            schedule.IsDeleted = true;

            // Cascade soft-delete future unmarked class sessions for this deleted schedule
            // Retain any session that has already been marked (Present or Absent) to preserve attendance records
            var associatedSessions = await _context.TblSessions
                .Where(s => s.RecurringScheduleId == id && !s.IsDeleted && s.StartDatetime >= DateTime.UtcNow && (s.Status == "Not Marked" || s.Status == "Holiday"))
                .ToListAsync();
            foreach (var s in associatedSessions)
            {
                s.IsDeleted = true;
                /*
                if (!string.IsNullOrEmpty(s.GoogleEventId))
                {
                    if (_backgroundJobClient is not null)
                    {
                        _backgroundJobClient.Enqueue<IGoogleCalendarService>(service => 
                            service.DeleteEventAsync(s.GoogleEventId));
                    }
                    else
                    {
                        await _googleCalendarService.DeleteEventAsync(s.GoogleEventId);
                    }
                }
                */
            }

            await _context.SaveChangesAsync();

            return Result.Success("Recurring schedule deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to delete recurring schedule: {ex.Message}");
        }
    }
    #endregion
}
