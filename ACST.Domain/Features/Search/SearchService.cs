using System.Security.Claims;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Search;
using ACST.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.Search;

public sealed class SearchService(
    AppDbContext context,
    IHttpContextAccessor? httpContextAccessor = null,
    ILogger<SearchService>? logger = null) : ISearchService
{
    private int? CurrentUserId
    {
        get
        {
            var claim = httpContextAccessor?.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out var userId) ? userId : null;
        }
    }

    private bool IsAdmin => httpContextAccessor?.HttpContext?.User?.IsInRole("Admin") ?? false;

    #region Search Module
    public async Task<Result<PagedResult<SearchModuleDto>>> SearchModuleAsync(
        SearchDto searchRequest,
        int pageNumber = 1,
        int pageSize = 10,
        long? semesterId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var normalizedPageNumber = pageNumber.NormalizePageNumber();
            var normalizedPageSize = pageSize.NormalizePageSize();

            var query = context.TblModules
                .AsNoTracking()
                .Where(m => !m.IsDeleted);

            if (httpContextAccessor?.HttpContext is not null && !IsAdmin)
            {
                if (CurrentUserId.HasValue)
                {
                    query = query.Where(m => m.UserId == CurrentUserId.Value);
                }
                else
                {
                    return Result<PagedResult<SearchModuleDto>>.Success(
                        PagedResult<SearchModuleDto>.Success([], new Pagination(normalizedPageNumber, normalizedPageSize, 0)));
                }
            }

            if (semesterId.HasValue)
            {
                query = query.Where(m => m.SemesterId == semesterId.Value);
            }

            if (searchRequest is not null)
            {
                bool isNpgsql = context.Database.IsNpgsql();
                if (!string.IsNullOrWhiteSpace(searchRequest.Name))
                {
                    var term = searchRequest.Name.Trim();
                    if (isNpgsql)
                    {
                        var pattern = $"%{term}%";
                        query = query.Where(m =>
                            EF.Functions.ILike(m.Name, pattern) ||
                            EF.Functions.ILike(m.ModuleCode, pattern) ||
                            (m.TeacherName != null && EF.Functions.ILike(m.TeacherName, pattern)));
                    }
                    else
                    {
                        query = query.Where(m =>
                            m.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            m.ModuleCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            (m.TeacherName != null && m.TeacherName.Contains(term, StringComparison.OrdinalIgnoreCase)));
                    }
                }
                if (!string.IsNullOrWhiteSpace(searchRequest.ModuleCode))
                {
                    var code = searchRequest.ModuleCode.Trim();
                    query = isNpgsql
                        ? query.Where(m => EF.Functions.ILike(m.ModuleCode, $"%{code}%"))
                        : query.Where(m => m.ModuleCode.Contains(code, StringComparison.OrdinalIgnoreCase));
                }
                if (!string.IsNullOrWhiteSpace(searchRequest.TeacherName))
                {
                    var teacher = searchRequest.TeacherName.Trim();
                    query = isNpgsql
                        ? query.Where(m => m.TeacherName != null && EF.Functions.ILike(m.TeacherName, $"%{teacher}%"))
                        : query.Where(m => m.TeacherName != null && m.TeacherName.Contains(teacher, StringComparison.OrdinalIgnoreCase));
                }
            }

            query = query.OrderBy(m => m.Name);

            int totalCount = await query.CountAsync(cancellationToken);

            var rawItems = await query
                .Paginate(normalizedPageNumber, normalizedPageSize)
                .Select(m => new SearchModuleDto
                {
                    Id = m.Id,
                    Name = m.Name,
                    ModuleCode = m.ModuleCode,
                    TeacherName = m.TeacherName,
                    SemesterId = m.SemesterId,
                    SemesterName = m.Semester != null ? m.Semester.Name : null,
                    CreatedAt = m.CreatedAt,
                    UpdatedAt = m.UpdatedAt
                })
                .ToListAsync(cancellationToken);

            var pagination = new Pagination(normalizedPageNumber, normalizedPageSize, totalCount);
            return Result<PagedResult<SearchModuleDto>>.Success(PagedResult<SearchModuleDto>.Success(rawItems, pagination));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "SearchModuleAsync => Failed to search modules");
            return Result<PagedResult<SearchModuleDto>>.SystemError("Failed to search modules.");
        }
    }
    #endregion

    #region Search Semester
    public async Task<Result<PagedResult<SearchSemesterDto>>> SearchSemesterAsync(
        SearchDto searchRequest,
        int pageNumber = 1,
        int pageSize = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var normalizedPageNumber = pageNumber.NormalizePageNumber();
            var normalizedPageSize = pageSize.NormalizePageSize();

            var query = context.TblSemesters
                .AsNoTracking()
                .Where(s => !s.IsDeleted);

            if (httpContextAccessor?.HttpContext is not null && !IsAdmin)
            {
                if (CurrentUserId.HasValue)
                {
                    query = query.Where(s => s.UserId == CurrentUserId.Value);
                }
                else
                {
                    return Result<PagedResult<SearchSemesterDto>>.Success(
                        PagedResult<SearchSemesterDto>.Success([], new Pagination(normalizedPageNumber, normalizedPageSize, 0)));
                }
            }

            if (searchRequest is not null && !string.IsNullOrWhiteSpace(searchRequest.Name))
            {
                var term = searchRequest.Name.Trim();
                query = context.Database.IsNpgsql()
                    ? query.Where(s => EF.Functions.ILike(s.Name, $"%{term}%"))
                    : query.Where(s => s.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
            }

            query = query.OrderByDescending(s => s.StartDate);

            int totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .Paginate(normalizedPageNumber, normalizedPageSize)
                .Select(s => new SearchSemesterDto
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

            var pagination = new Pagination(normalizedPageNumber, normalizedPageSize, totalCount);
            return Result<PagedResult<SearchSemesterDto>>.Success(PagedResult<SearchSemesterDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "SearchSemesterAsync => Failed to search semesters");
            return Result<PagedResult<SearchSemesterDto>>.SystemError("Failed to search semesters.");
        }
    }
    #endregion

    #region Search Session
    public async Task<Result<PagedResult<SearchClassSessionDto>>> SearchSessionAsync(
        SearchDto searchRequest,
        int pageNumber = 1,
        int pageSize = 10,
        long? semesterId = null,
        long? moduleId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var normalizedPageNumber = pageNumber.NormalizePageNumber();
            var normalizedPageSize = pageSize.NormalizePageSize();

            var query = context.TblSessions
                .AsNoTracking()
                .Where(s => !s.IsDeleted && (s.Module == null || !s.Module.IsDeleted) && (s.Semester == null || !s.Semester.IsDeleted));

            if (httpContextAccessor?.HttpContext is not null && !IsAdmin)
            {
                if (CurrentUserId.HasValue)
                {
                    query = query.Where(s => s.UserId == CurrentUserId.Value);
                }
                else
                {
                    return Result<PagedResult<SearchClassSessionDto>>.Success(
                        PagedResult<SearchClassSessionDto>.Success([], new Pagination(normalizedPageNumber, normalizedPageSize, 0)));
                }
            }

            if (semesterId.HasValue) query = query.Where(s => s.SemesterId == semesterId.Value);
            if (moduleId.HasValue) query = query.Where(s => s.ModuleId == moduleId.Value);

            if (searchRequest is not null && !string.IsNullOrWhiteSpace(searchRequest.Name))
            {
                var term = searchRequest.Name.Trim();
                if (context.Database.IsNpgsql())
                {
                    var pattern = $"%{term}%";
                    query = query.Where(s =>
                        (s.Module != null && EF.Functions.ILike(s.Module.Name, pattern)) ||
                        (s.Module != null && EF.Functions.ILike(s.Module.ModuleCode, pattern)) ||
                        (s.Module != null && s.Module.TeacherName != null && EF.Functions.ILike(s.Module.TeacherName, pattern)) ||
                        (s.Semester != null && EF.Functions.ILike(s.Semester.Name, pattern)));
                }
                else
                {
                    query = query.Where(s =>
                        (s.Module != null && s.Module.Name.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                        (s.Module != null && s.Module.ModuleCode.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                        (s.Module != null && s.Module.TeacherName != null && s.Module.TeacherName.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                        (s.Semester != null && s.Semester.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
                }
            }

            int totalCount = await query.CountAsync(cancellationToken);

            var items = await query
                .OrderBy(s => s.StartDatetime)
                .Paginate(normalizedPageNumber, normalizedPageSize)
                .Select(s => new SearchClassSessionDto
                {
                    Id = s.Id,
                    ModuleId = s.ModuleId,
                    ModuleName = s.Module.Name,
                    ModuleCode = s.Module.ModuleCode,
                    SemesterId = s.SemesterId,
                    SemesterName = s.Semester.Name,
                    SessionDate = s.SessionDate,
                    StartDatetime = s.StartDatetime,
                    EndDatetime = s.EndDatetime,
                    Status = s.Status,
                    MagicLinkToken = Guid.Empty,
                    GoogleEventId = s.GoogleEventId
                })
                .ToListAsync(cancellationToken);

            var pagination = new Pagination(normalizedPageNumber, normalizedPageSize, totalCount);
            return Result<PagedResult<SearchClassSessionDto>>.Success(PagedResult<SearchClassSessionDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            logger?.LogError(ex, "SearchSessionAsync => Failed to search class sessions");
            return Result<PagedResult<SearchClassSessionDto>>.SystemError("Failed to search class sessions.");
        }
    }
    #endregion
}
