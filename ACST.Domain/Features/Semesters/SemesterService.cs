using System.Security.Claims;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Semester;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.Semesters;

public sealed class SemesterService(
    AppDbContext context,
    IGoogleCalendarService googleCalendarService,
    IHttpContextAccessor? httpContextAccessor = null,
    ILogger<SemesterService>? logger = null) : ISemesterService
{
    private const int MaxLengthInDays = 366;
    private static readonly string TooLongMessage = $"A semester cannot be longer than {MaxLengthInDays} days.";

    private readonly IGoogleCalendarService _googleCalendarService = googleCalendarService;

    private int? CurrentUserId
    {
        get
        {
            var claim = httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out var userId) ? userId : null;
        }
    }

    private bool IsAdmin => httpContextAccessor?.HttpContext?.User?.IsInRole("Admin") ?? false;

    private bool CanAccess(TblSemester semester)
    {
        if (httpContextAccessor?.HttpContext is null || IsAdmin) return true;
        return CurrentUserId.HasValue && semester.UserId == CurrentUserId.Value;
    }

    private static bool IsTooLong(DateOnly startDate, DateOnly endDate) => endDate.DayNumber - startDate.DayNumber > MaxLengthInDays;

    private IQueryable<TblSemester> ActiveSemesterQuery
    {
        get
        {
            var query = context.TblSemesters.AsNoTracking().Where(s => !s.IsDeleted);
            if (httpContextAccessor?.HttpContext is null || IsAdmin)
            {
                return query;
            }
            if (CurrentUserId.HasValue)
            {
                return query.Where(s => s.UserId == CurrentUserId.Value);
            }
            return query.Where(_ => false);
        }
    }

    #region Get All Semesters
    public async Task<Result<PagedResult<SemesterDto>>> GetAllSemestersAsync(
        PaginationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result<PagedResult<SemesterDto>>.Validation("Pagination request cannot be null.");
        }

        try
        {
            var query = ActiveSemesterQuery.OrderByDescending(s => s.StartDate);
            var pageNumber = request.PageNumber.NormalizePageNumber();
            var pageSize = request.PageSize.NormalizePageSize();

            int totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .Paginate(pageNumber, pageSize)
                .Select(s => new SemesterDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    StartDate = s.StartDate,
                    EndDate = s.EndDate,
                    LectureEndDate = s.LectureEndDate,
                    CreatedAt = s.CreatedAt,
                    UpdatedAt = s.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            var pagination = new Pagination(pageNumber, pageSize, totalCount);
            return Result<PagedResult<SemesterDto>>.Success(PagedResult<SemesterDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "GetAllSemestersAsync => Failed to retrieve semesters");
            return Result<PagedResult<SemesterDto>>.SystemError("Failed to retrieve semesters.");
        }
    }
    #endregion

    #region Get Semester By Id
    public async Task<Result<SemesterDto>> GetSemesterByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var semester = await ActiveSemesterQuery.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

            if (semester is null)
            {
                return Result<SemesterDto>.NotFound("Semester not found.");
            }

            return Result<SemesterDto>.Success(new SemesterDto
            {
                Id = semester.Id,
                Name = semester.Name,
                StartDate = semester.StartDate,
                EndDate = semester.EndDate,
                LectureEndDate = semester.LectureEndDate,
                CreatedAt = semester.CreatedAt,
                UpdatedAt = semester.UpdatedAt
            });
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "GetSemesterByIdAsync => Failed to retrieve semester {SemesterId}", id);
            return Result<SemesterDto>.SystemError("Error retrieving semester.");
        }
    }
    #endregion

    #region Create Semester
    public async Task<Result<SemesterDto>> CreateSemesterAsync(CreateSemesterRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.StartDate > request.EndDate)
            {
                return Result<SemesterDto>.Validation("Start date cannot be after end date.");
            }

            if (request.LectureEndDate.HasValue &&
                (request.LectureEndDate.Value < request.StartDate || request.LectureEndDate.Value > request.EndDate))
            {
                return Result<SemesterDto>.Validation("Lecture end date must fall between semester start date and end date.");
            }

            if (IsTooLong(request.StartDate, request.EndDate))
            {
                return Result<SemesterDto>.Validation(TooLongMessage);
            }

            var semester = new TblSemester
            {
                Name = request.Name,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                LectureEndDate = request.LectureEndDate,
                UserId = CurrentUserId,
                IsDeleted = false
            };

            context.TblSemesters.Add(semester);
            await context.SaveChangesAsync(cancellationToken);

            return Result<SemesterDto>.Success(new SemesterDto
            {
                Id = semester.Id,
                Name = semester.Name,
                StartDate = semester.StartDate,
                EndDate = semester.EndDate,
                LectureEndDate = semester.LectureEndDate,
                CreatedAt = semester.CreatedAt,
                UpdatedAt = semester.UpdatedAt
            }, "Semester created successfully.");
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "CreateSemesterAsync => Failed to create semester");
            return Result<SemesterDto>.SystemError("Failed to create semester.");
        }
    }
    #endregion

    #region Update Semester
    public async Task<Result<SemesterDto>> UpdateSemesterAsync(long id, UpdateSemesterRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            if (request.StartDate > request.EndDate)
            {
                return Result<SemesterDto>.Validation("Start date cannot be after end date.");
            }

            if (request.LectureEndDate.HasValue &&
                (request.LectureEndDate.Value < request.StartDate || request.LectureEndDate.Value > request.EndDate))
            {
                return Result<SemesterDto>.Validation("Lecture end date must fall between semester start date and end date.");
            }

            // A retrying execution strategy only accepts a transaction that it can replay as a whole.
            return await context.Database.CreateExecutionStrategy().ExecuteAsync(
                token => UpdateSemesterInTransactionAsync(id, request, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "UpdateSemesterAsync => Failed to update semester {SemesterId}", id);
            return Result<SemesterDto>.SystemError("Failed to update semester.");
        }
    }

    private async Task<Result<SemesterDto>> UpdateSemesterInTransactionAsync(long id, UpdateSemesterRequest request, CancellationToken cancellationToken)
    {
        // A retry must not save entities still tracked from the failed attempt.
        context.ChangeTracker.Clear();

        // Returning without a commit rolls back when the transaction is disposed.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var semester = await context.TblSemesters.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (semester is null || !CanAccess(semester))
        {
            return Result<SemesterDto>.NotFound("Semester not found.");
        }

        if (!string.IsNullOrEmpty(request.Name))
        {
            semester.Name = request.Name;
        }

        if (request.StartDate != default)
        {
            semester.StartDate = request.StartDate;
        }

        if (request.EndDate != default)
        {
            semester.EndDate = request.EndDate;
        }

        // An empty date keeps the stored value, so check the final dates.
        if (IsTooLong(semester.StartDate, semester.EndDate))
        {
            return Result<SemesterDto>.Validation(TooLongMessage);
        }

        semester.LectureEndDate = request.LectureEndDate;

        var lectureEnd = semester.LectureEndDate ?? semester.EndDate;

        var outOfRangeQuery = context.TblSessions
            .Where(s => s.SemesterId == semester.Id && !s.IsDeleted &&
                       (s.SessionDate < semester.StartDate || s.SessionDate > lectureEnd));

        if (context.Database.IsRelational())
        {
            await outOfRangeQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true), cancellationToken);
        }
        else
        {
            var outOfRangeSessions = await outOfRangeQuery.ToListAsync(cancellationToken);
            foreach (var s in outOfRangeSessions)
            {
                s.IsDeleted = true;
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<SemesterDto>.Success(new SemesterDto
        {
            Id = semester.Id,
            Name = semester.Name,
            StartDate = semester.StartDate,
            EndDate = semester.EndDate,
            LectureEndDate = semester.LectureEndDate,
            CreatedAt = semester.CreatedAt,
            UpdatedAt = semester.UpdatedAt
        }, "Semester updated successfully.");
    }
    #endregion

    #region Delete Semester
    public async Task<Result> DeleteSemesterAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            // A retrying execution strategy only accepts a transaction that it can replay as a whole.
            return await context.Database.CreateExecutionStrategy().ExecuteAsync(
                token => DeleteSemesterInTransactionAsync(id, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "DeleteSemesterAsync => Failed to delete semester {SemesterId}", id);
            return Result.SystemError("Failed to delete semester.");
        }
    }

    private async Task<Result> DeleteSemesterInTransactionAsync(long id, CancellationToken cancellationToken)
    {
        // A retry must not save entities still tracked from the failed attempt.
        context.ChangeTracker.Clear();

        // Returning without a commit rolls back when the transaction is disposed.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);

        var semester = await context.TblSemesters.FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (semester is null || !CanAccess(semester))
        {
            return Result.NotFound("Semester not found.");
        }

        semester.IsDeleted = true;

        var modulesQuery = context.TblModules.Where(m => m.SemesterId == id && !m.IsDeleted);
        if (context.Database.IsRelational())
        {
            await modulesQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true), cancellationToken);
        }
        else
        {
            var modules = await modulesQuery.ToListAsync(cancellationToken);
            foreach (var module in modules) module.IsDeleted = true;
        }

        var schedulesQuery = context.TblRecurringSchedules.Where(s => s.SemesterId == id && !s.IsDeleted);
        if (context.Database.IsRelational())
        {
            await schedulesQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true), cancellationToken);
        }
        else
        {
            var schedules = await schedulesQuery.ToListAsync(cancellationToken);
            foreach (var schedule in schedules) schedule.IsDeleted = true;
        }

        var sessionsQuery = context.TblSessions.Where(s => s.SemesterId == id && !s.IsDeleted);
        if (context.Database.IsRelational())
        {
            await sessionsQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true), cancellationToken);
        }
        else
        {
            var sessions = await sessionsQuery.ToListAsync(cancellationToken);
            foreach (var session in sessions) session.IsDeleted = true;
        }

        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result.Success("Semester and all its associated modules, schedules, and sessions deleted successfully.");
    }
    #endregion
}
