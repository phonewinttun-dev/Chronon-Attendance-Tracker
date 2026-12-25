using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Module;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using ACST.Domain.Features.ClassSessions;
using ACST.Domain.DTOs.ClassSession;

using Microsoft.AspNetCore.Http;
using System.Security.Claims;

namespace ACST.Domain.Features.Modules;

public sealed class ModuleService : IModuleService
{
    private readonly AppDbContext _context;
    private readonly IGoogleCalendarService _googleCalendarService;
    private readonly IClassSessionService _classSessionService;
    private readonly IHttpContextAccessor? _httpContextAccessor;
    private readonly ILogger<ModuleService>? _logger;

    public ModuleService(
        AppDbContext context,
        IGoogleCalendarService googleCalendarService,
        IClassSessionService classSessionService,
        IHttpContextAccessor? httpContextAccessor = null,
        ILogger<ModuleService>? logger = null)
    {
        _context = context;
        _googleCalendarService = googleCalendarService;
        _classSessionService = classSessionService;
        _httpContextAccessor = httpContextAccessor;
        _logger = logger;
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

    private IQueryable<TblModule> ActiveModuleQuery
    {
        get
        {
            var query = _context.TblModules.AsNoTracking().Include(m => m.Semester).Where(m => !m.IsDeleted);
            if (_httpContextAccessor?.HttpContext == null || IsAdmin)
            {
                return query;
            }
            if (CurrentUserId.HasValue)
            {
                return query.Where(m => m.UserId == CurrentUserId.Value);
            }
            return query.Where(_ => false);
        }
    }

    #region Get All Modules
    public async Task<Result<PagedResult<ModuleDto>>> GetAllModulesAsync(GetModulesRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            return Result<PagedResult<ModuleDto>>.Validation("Pagination request cannot be null.");
        }

        try
        {
            var pageNumber = request.PageNumber.NormalizePageNumber();
            var pageSize = request.PageSize.NormalizePageSize();
            var query = ActiveModuleQuery;

            if (request.SemesterId is long semesterId)
            {
                query = query.Where(m => m.SemesterId == semesterId);
            }

            query = query.WhereMatchesTerm(request.Search, _context.Database.IsNpgsql());

            int totalCount = await query.CountAsync(cancellationToken);
            if (totalCount == 0)
            {
                return Result<PagedResult<ModuleDto>>.Success(PagedResult<ModuleDto>.Success([], new Pagination(pageNumber, pageSize, 0)));
            }

            query = query.OrderBy(m => m.Name);

            var rawItems = await query.Select(m => new
                    {
                        m.Id,
                        m.Name,
                        m.ModuleCode,
                        m.TeacherName,
                        m.SemesterId,
                        SemesterName = m.Semester != null ? m.Semester.Name : null,
                        TotalValidSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status != "Holiday" && s.Status != "Cancelled"),
                        PresentSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status == "Present"),
                        AbsentSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status == "Absent"),
                        Schedules = m.TblRecurringSchedules
                            .Where(s => !s.IsDeleted)
                            .Select(s => new RecurringScheduleDto
                            {
                                Id = s.Id,
                                ModuleId = s.ModuleId,
                                ModuleName = m.Name,
                                SemesterId = s.SemesterId,
                                SemesterName = s.Semester.Name,
                                DayOfWeek = s.DayOfWeek,
                                StartTime = s.StartTime,
                                EndTime = s.EndTime,
                                EffectiveStartDate = s.EffectiveStartDate,
                                EffectiveEndDate = s.EffectiveEndDate
                            }).ToList(),
                        m.CreatedAt,
                        m.UpdatedAt
                    })
                    .Paginate(pageNumber, pageSize)
                    .ToListAsync(cancellationToken);

                var items = rawItems.Select(m => {
                    var completed = m.PresentSessions + m.AbsentSessions;
                    return new ModuleDto
                    {
                        Id = m.Id,
                        Name = m.Name,
                        ModuleCode = m.ModuleCode,
                        TeacherName = m.TeacherName,
                        SemesterId = m.SemesterId,
                        SemesterName = m.SemesterName,
                        TotalValidSessions = m.TotalValidSessions,
                        PresentSessions = m.PresentSessions,
                        AbsentSessions = m.AbsentSessions,
                        CompletedSessions = completed,
                        AttendanceRate = completed > 0 ? Math.Round((double)m.PresentSessions / completed * 100, 2) : 0,
                        Schedules = m.Schedules,
                        CreatedAt = m.CreatedAt,
                        UpdatedAt = m.UpdatedAt
                    };
                }).ToList();

                var pagination = new Pagination(pageNumber, pageSize, totalCount);

                return Result<PagedResult<ModuleDto>>.Success(PagedResult<ModuleDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            return Result<PagedResult<ModuleDto>>.SystemError($"Failed to retrieve modules: {ex.Message}");
        }
    }
    #endregion

    #region Get module by ID
    public async Task<Result<ModuleDto>> GetModuleByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var moduleData = await ActiveModuleQuery
                .Where(m => m.Id == id && !m.IsDeleted)
                .Select(m => new
                {
                    m.Id,
                    m.Name,
                    m.ModuleCode,
                    m.TeacherName,
                    m.SemesterId,
                    SemesterName = m.Semester != null ? m.Semester.Name : null,
                    TotalValidSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status != "Holiday" && s.Status != "Cancelled"),
                    PresentSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status == "Present"),
                    AbsentSessions = m.TblSessions.Count(s => !s.IsDeleted && s.Status == "Absent"),
                    Schedules = m.TblRecurringSchedules
                        .Where(s => !s.IsDeleted)
                        .Select(s => new RecurringScheduleDto
                        {
                            Id = s.Id,
                            ModuleId = s.ModuleId,
                            ModuleName = m.Name,
                            SemesterId = s.SemesterId,
                            SemesterName = s.Semester.Name,
                            DayOfWeek = s.DayOfWeek,
                            StartTime = s.StartTime,
                            EndTime = s.EndTime,
                            EffectiveStartDate = s.EffectiveStartDate,
                            EffectiveEndDate = s.EffectiveEndDate
                        }).ToList(),
                    m.CreatedAt,
                    m.UpdatedAt
                })
                .FirstOrDefaultAsync();

            if (moduleData == null)
            {
                return Result<ModuleDto>.Failure("Module not found.");
            }

            var completed = moduleData.PresentSessions + moduleData.AbsentSessions;
            return Result<ModuleDto>.Success(new ModuleDto
            {
                Id = moduleData.Id,
                Name = moduleData.Name,
                ModuleCode = moduleData.ModuleCode,
                TeacherName = moduleData.TeacherName,
                SemesterId = moduleData.SemesterId,
                SemesterName = moduleData.SemesterName,
                TotalValidSessions = moduleData.TotalValidSessions,
                PresentSessions = moduleData.PresentSessions,
                AbsentSessions = moduleData.AbsentSessions,
                CompletedSessions = completed,
                AttendanceRate = completed > 0 ? Math.Round((double)moduleData.PresentSessions / completed * 100, 2) : 0,
                Schedules = moduleData.Schedules,
                CreatedAt = moduleData.CreatedAt,
                UpdatedAt = moduleData.UpdatedAt
            });
        }
        catch (Exception ex)
        {
            return Result<ModuleDto>.Failure($"Error retrieving module: {ex.Message}");
        }
    }
    #endregion

    #region Create Module
    public async Task<Result<ModuleDto>> CreateModuleAsync(CreateModuleRequest request, CancellationToken cancellationToken = default)
    {
        // Validations
        if (request.Schedules != null && request.Schedules.Any())
        {
            if (!request.SemesterId.HasValue)
            {
                return Result<ModuleDto>.Failure("Semester is required when adding schedules.");
            }

            foreach (var schRequest in request.Schedules)
            {
                if (schRequest.StartTime >= schRequest.EndTime)
                {
                    return Result<ModuleDto>.Failure("Start time must be before end time for all schedules.");
                }
            }
        }

        try
        {
            // A retrying execution strategy only accepts a transaction that it can replay as a whole.
            return await _context.Database.CreateExecutionStrategy().ExecuteAsync(
                token => CreateModuleInTransactionAsync(request, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "[ACST.Domain] CreateModuleAsync => Unexpected error");
            return Result<ModuleDto>.Failure("An unexpected error occurred while creating the module.");
        }
    }

    private async Task<Result<ModuleDto>> CreateModuleInTransactionAsync(CreateModuleRequest request, CancellationToken cancellationToken)
    {
        // A retry must not save entities still tracked from the failed attempt.
        _context.ChangeTracker.Clear();

        // Returning without a commit rolls back when the transaction is disposed.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        string? semesterName = null;
        var ownerId = CurrentUserId;
        if (request.SemesterId.HasValue)
        {
            var semester = await _context.TblSemesters
                .FirstOrDefaultAsync(s => s.Id == request.SemesterId.Value && !s.IsDeleted, cancellationToken);

            if (semester is null || !CanAccess(semester.UserId))
            {
                return Result<ModuleDto>.Failure("Selected semester does not exist.");
            }

            ownerId = semester.UserId;
            semesterName = semester.Name;
        }

        var module = new TblModule
        {
            Name = request.Name,
            ModuleCode = request.ModuleCode,
            TeacherName = request.TeacherName,
            SemesterId = request.SemesterId,
            UserId = ownerId,
            IsDeleted = false
        };

        _context.TblModules.Add(module);
        await _context.SaveChangesAsync(cancellationToken); // Generates module.Id

        // Save schedules if any
        if (request.Schedules != null && request.Schedules.Any() && request.SemesterId.HasValue)
        {
            var semesterIdValue = request.SemesterId.Value;
            foreach (var schRequest in request.Schedules)
            {
                var schedule = new TblRecurringSchedule
                {
                    ModuleId = module.Id,
                    SemesterId = semesterIdValue,
                    UserId = ownerId,
                    DayOfWeek = schRequest.DayOfWeek,
                    StartTime = schRequest.StartTime,
                    EndTime = schRequest.EndTime,
                    EffectiveStartDate = schRequest.EffectiveStartDate,
                    EffectiveEndDate = schRequest.EffectiveEndDate,
                    IsActive = true,
                    IsDeleted = false
                };
                _context.TblRecurringSchedules.Add(schedule);
            }
            await _context.SaveChangesAsync(cancellationToken);

            if (request.GenerateSessions)
            {
                var generation = await _classSessionService.GenerateSessionsAsync(new GenerateSessionsRequest
                {
                    SemesterId = semesterIdValue,
                    ModuleId = module.Id,
                    SyncWithGoogleCalendar = request.SyncWithGoogleCalendar
                }, cancellationToken);

                // NotFound only means there are no schedules to generate from.
                if (generation.IsFailure && generation.ErrorType != ErrorType.NotFound)
                {
                    return Result<ModuleDto>.Failure(generation.Message, generation.ErrorType);
                }
            }
        }

        // Fetch saved schedules (removed redundant Include)
        var schedulesList = new List<RecurringScheduleDto>();
        if (request.Schedules != null && request.Schedules.Any() && request.SemesterId.HasValue)
        {
            schedulesList = await _context.TblRecurringSchedules
                .Where(s => s.ModuleId == module.Id && !s.IsDeleted)
                .Select(s => new RecurringScheduleDto
                {
                    Id = s.Id,
                    ModuleId = s.ModuleId,
                    ModuleName = module.Name,
                    SemesterId = s.SemesterId,
                    SemesterName = s.Semester != null ? s.Semester.Name : string.Empty,
                    DayOfWeek = s.DayOfWeek,
                    StartTime = s.StartTime,
                    EndTime = s.EndTime,
                    EffectiveStartDate = s.EffectiveStartDate,
                    EffectiveEndDate = s.EffectiveEndDate,
                    IsActive = s.IsActive,
                    CreatedAt = s.CreatedAt,
                    UpdatedAt = s.UpdatedAt
                })
                .ToListAsync(cancellationToken);
        }

        // Commit transaction after all steps succeed
        await transaction.CommitAsync(cancellationToken);

        return Result<ModuleDto>.Success(new ModuleDto
        {
            Id = module.Id,
            Name = module.Name,
            ModuleCode = module.ModuleCode,
            TeacherName = module.TeacherName,
            SemesterId = module.SemesterId,
            SemesterName = semesterName,
            AttendanceRate = 0,
            TotalValidSessions = 0,
            PresentSessions = 0,
            AbsentSessions = 0,
            CompletedSessions = 0,
            Schedules = schedulesList,
            CreatedAt = module.CreatedAt,
            UpdatedAt = module.UpdatedAt
        }, "Module created successfully.");
    }
    #endregion

    #region Update Module
    public async Task<Result<ModuleDto>> UpdateModuleAsync(long id, UpdateModuleRequest request, CancellationToken cancellationToken = default)
    {
        // Validation
        if (request.Schedules != null)
        {
            if (request.Schedules.Any() && !request.SemesterId.HasValue)
            {
                return Result<ModuleDto>.Failure("Semester is required when adding schedules.");
            }
            foreach (var schReq in request.Schedules)
            {
                if (schReq.StartTime >= schReq.EndTime)
                {
                    return Result<ModuleDto>.Failure("Start time must be before end time for all schedules.");
                }
            }
        }

        try
        {
            // A retrying execution strategy only accepts a transaction that it can replay as a whole.
            return await _context.Database.CreateExecutionStrategy().ExecuteAsync(
                token => UpdateModuleInTransactionAsync(id, request, token),
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "[ACST.Domain] UpdateModuleAsync => Unexpected error for ModuleId={ModuleId}", id);
            return Result<ModuleDto>.Failure("Failed to update module due to an internal server error.");
        }
    }

    private async Task<Result<ModuleDto>> UpdateModuleInTransactionAsync(long id, UpdateModuleRequest request, CancellationToken cancellationToken)
    {
        // A retry must not save entities still tracked from the failed attempt.
        _context.ChangeTracker.Clear();

        // Returning without a commit rolls back when the transaction is disposed.
        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        var module = await _context.TblModules.FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted, cancellationToken);

        if (module is null || !CanAccess(module.UserId))
        {
            return Result<ModuleDto>.Failure("Module not found.");
        }

        string? semesterName = null;
        if (request.SemesterId is long semesterId)
        {
            var semester = await _context.TblSemesters.FirstOrDefaultAsync(s => s.Id == semesterId && !s.IsDeleted, cancellationToken);
            if (semester is null || semester.UserId != module.UserId)
            {
                return Result<ModuleDto>.Failure("Selected semester does not exist or is deleted.");
            }
            semesterName = semester.Name;
        }

        module.Name = request.Name;
        module.ModuleCode = request.ModuleCode;
        module.TeacherName = request.TeacherName;
        module.SemesterId = request.SemesterId;
        module.UpdatedAt = DateTime.UtcNow;

        // Fetch active schedules once to reduce database calls
        var existingSchedules = await _context.TblRecurringSchedules
            .Where(s => s.ModuleId == id && !s.IsDeleted)
            .ToListAsync(cancellationToken);

        var changedScheduleIds = new List<long>();
        if (request.Schedules != null)
        {
            var requestScheduleIds = request.Schedules
                .Where(s => s.Id.HasValue && s.Id.Value > 0)
                .Select(s => s.Id!.Value)
                .ToHashSet();

            var schedulesToDelete = existingSchedules
                .Where(s => !requestScheduleIds.Contains(s.Id))
                .ToList();

            var toDeleteIds = schedulesToDelete.Select(d => d.Id).ToList();
            if (toDeleteIds.Any())
            {
                foreach (var s in schedulesToDelete)
                {
                    s.IsDeleted = true;
                    s.UpdatedAt = DateTime.UtcNow;
                }

                var associatedSessions = await _context.TblSessions
                    .Where(s => toDeleteIds.Contains(s.RecurringScheduleId) && !s.IsDeleted && s.StartDatetime >= DateTime.UtcNow && (s.Status == "Not Marked" || s.Status == "Holiday"))
                    .ToListAsync(cancellationToken);
                foreach (var session in associatedSessions)
                {
                    session.IsDeleted = true;
                }
            }

            foreach (var schedReq in request.Schedules)
            {
                if (schedReq.Id.HasValue && schedReq.Id.Value > 0)
                {
                    var existing = existingSchedules.FirstOrDefault(s => s.Id == schedReq.Id.Value);
                    if (existing != null)
                    {
                        if (existing.SemesterId != request.SemesterId || existing.DayOfWeek != schedReq.DayOfWeek ||
                            existing.StartTime != schedReq.StartTime || existing.EndTime != schedReq.EndTime ||
                            existing.EffectiveStartDate != schedReq.EffectiveStartDate || existing.EffectiveEndDate != schedReq.EffectiveEndDate)
                        {
                            changedScheduleIds.Add(existing.Id);
                        }

                        existing.SemesterId = request.SemesterId ?? 0;
                        existing.DayOfWeek = schedReq.DayOfWeek;
                        existing.StartTime = schedReq.StartTime;
                        existing.EndTime = schedReq.EndTime;
                        existing.EffectiveStartDate = schedReq.EffectiveStartDate;
                        existing.EffectiveEndDate = schedReq.EffectiveEndDate;
                        existing.UpdatedAt = DateTime.UtcNow;
                    }
                }
                else
                {
                    var newSchedule = new TblRecurringSchedule
                    {
                        ModuleId = id,
                        SemesterId = request.SemesterId ?? 0,
                        UserId = module.UserId,
                        DayOfWeek = schedReq.DayOfWeek,
                        StartTime = schedReq.StartTime,
                        EndTime = schedReq.EndTime,
                        EffectiveStartDate = schedReq.EffectiveStartDate,
                        EffectiveEndDate = schedReq.EffectiveEndDate,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _context.TblRecurringSchedules.Add(newSchedule);
                }
            }
        }
        await _context.SaveChangesAsync(cancellationToken);
        if (request.Schedules != null && request.SemesterId is long validSemesterId)
        {
            // The form sends every schedule on each save. Rebuild only the changed ones, to keep manual session edits.
            var generation = changedScheduleIds.Count > 0
                ? await _classSessionService.RebuildFutureSessionsAsync(validSemesterId, id, changedScheduleIds, cancellationToken)
                : await _classSessionService.GenerateSessionsAsync(new GenerateSessionsRequest { SemesterId = validSemesterId, ModuleId = id }, cancellationToken);

            // Without changed schedules, NotFound only means there are no schedules to generate from.
            if (generation.IsFailure && (changedScheduleIds.Count > 0 || generation.ErrorType != ErrorType.NotFound))
            {
                return Result<ModuleDto>.Failure(generation.Message, generation.ErrorType);
            }
        }
        // Combine attendance counting into a single query
        var sessionStats = await _context.TblSessions
            .Where(s => s.ModuleId == id && !s.IsDeleted)
            .GroupBy(s => 1)
            .Select(g => new
            {
                TotalValid = g.Count(s => s.Status != "Holiday" && s.Status != "Cancelled"),
                Present = g.Count(s => s.Status == "Present"),
                Absent = g.Count(s => s.Status == "Absent")
            })
            .FirstOrDefaultAsync(cancellationToken);
        var totalValid = sessionStats?.TotalValid ?? 0;
        var present = sessionStats?.Present ?? 0;
        var absent = sessionStats?.Absent ?? 0;
        var completed = present + absent;
        var rate = completed > 0 ? Math.Round((double)present / completed * 100, 2) : 0;
        var schedulesList = await _context.TblRecurringSchedules
            .Where(s => s.ModuleId == id && !s.IsDeleted)
            .Select(s => new RecurringScheduleDto
            {
                Id = s.Id,
                ModuleId = s.ModuleId,
                ModuleName = module.Name,
                SemesterId = s.SemesterId,
                SemesterName = s.Semester != null ? s.Semester.Name : string.Empty,
                DayOfWeek = s.DayOfWeek,
                StartTime = s.StartTime,
                EndTime = s.EndTime,
                EffectiveStartDate = s.EffectiveStartDate,
                EffectiveEndDate = s.EffectiveEndDate,
                IsActive = s.IsActive,
                CreatedAt = s.CreatedAt,
                UpdatedAt = s.UpdatedAt
            })
            .ToListAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Result<ModuleDto>.Success(new ModuleDto
        {
            Id = module.Id,
            Name = module.Name,
            ModuleCode = module.ModuleCode,
            TeacherName = module.TeacherName,
            SemesterId = module.SemesterId,
            SemesterName = semesterName,
            AttendanceRate = rate,
            TotalValidSessions = totalValid,
            PresentSessions = present,
            AbsentSessions = absent,
            CompletedSessions = completed,
            Schedules = schedulesList,
            CreatedAt = module.CreatedAt,
            UpdatedAt = module.UpdatedAt
        }, "Module updated successfully.");
    }
    #endregion

    #region Delete Module
    public async Task<Result> DeleteModuleAsync(long id, CancellationToken cancellationToken = default)
    {
        try
        {
            var module = await _context.TblModules.FirstOrDefaultAsync(m => m.Id == id && !m.IsDeleted);

            if (module == null || !CanAccess(module.UserId))
            {
                return Result.Failure("Module not found.");
            }

            module.IsDeleted = true;

            // Cascade soft-delete associated recurring schedules
            var schedulesQuery = _context.TblRecurringSchedules
                .Where(s => s.ModuleId == id && !s.IsDeleted);

            if (_context.Database.IsRelational())
            {
                await schedulesQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true));
            }
            else
            {
                var schedules = await schedulesQuery.ToListAsync();
                foreach (var schedule in schedules)
                {
                    schedule.IsDeleted = true;
                }
            }

            // Cascade soft-delete associated class sessions
            var sessionsQuery = _context.TblSessions
                .Where(s => s.ModuleId == id && !s.IsDeleted);

            if (_context.Database.IsRelational())
            {
                await sessionsQuery.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsDeleted, true));
            }
            else
            {
                var sessions = await sessionsQuery.ToListAsync();
                foreach (var session in sessions)
                {
                    session.IsDeleted = true;
                }
            }

            await _context.SaveChangesAsync();

            return Result.Success("Module deleted successfully.");
        }
        catch (Exception ex)
        {
            return Result.Failure($"Failed to delete module: {ex.Message}");
        }
    }
    #endregion
}
