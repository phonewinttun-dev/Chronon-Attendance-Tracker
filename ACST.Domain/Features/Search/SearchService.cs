using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Search;
using ACST.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ACST.Domain.Features.Search
{
    public sealed class SearchService : ISearchService
    {
        private readonly AppDbContext _context;
        private readonly IHttpContextAccessor? _httpContextAccessor;

        public SearchService(AppDbContext context, IHttpContextAccessor? httpContextAccessor = null)
        {
            _context = context;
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

        #region Search Module
        public async Task<PagedResult<SearchModuleDto>> SearchModuleAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10, long? semesterId = null)
        {
            try
            {
                var query = _context.TblModules
                    .AsNoTracking()
                    .Where(m => !m.IsDeleted);

                if (_httpContextAccessor?.HttpContext != null && !IsAdmin)
                {
                    if (CurrentUserId.HasValue)
                    {
                        query = query.Where(m => m.UserId == CurrentUserId.Value);
                    }
                    else
                    {
                        return PagedResult<SearchModuleDto>.Success(new List<SearchModuleDto>(), new Pagination(pageNumber, pageSize, 0));
                    }
                }

                if (semesterId.HasValue)
                {
                    query = query.Where(m => m.SemesterId == semesterId.Value);
                }

                if (searchRequest != null)
                {
                    bool isNpgsql = _context.Database.IsNpgsql();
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

                int totalCount = await query.CountAsync();

                var rawItems = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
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
                    .ToListAsync();

                var pagination = new Pagination(pageNumber, pageSize, totalCount);
                return PagedResult<SearchModuleDto>.Success(rawItems, pagination);
            }
            catch (Exception ex)
            {
                return PagedResult<SearchModuleDto>.Failure($"Failed to search modules: {ex.Message}");
            }
        }
        #endregion

        #region Search Semester
        public async Task<PagedResult<SearchSemesterDto>> SearchSemesterAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10)
        {
            try
            {
                var query = _context.TblSemesters
                    .AsNoTracking()
                    .Where(s => !s.IsDeleted);

                if (_httpContextAccessor?.HttpContext != null && !IsAdmin)
                {
                    if (CurrentUserId.HasValue)
                    {
                        query = query.Where(s => s.UserId == CurrentUserId.Value);
                    }
                    else
                    {
                        return PagedResult<SearchSemesterDto>.Success(new List<SearchSemesterDto>(), new Pagination(pageNumber, pageSize, 0));
                    }
                }

                if (searchRequest != null && !string.IsNullOrWhiteSpace(searchRequest.Name))
                {
                    var term = searchRequest.Name.Trim();
                    query = _context.Database.IsNpgsql()
                        ? query.Where(s => EF.Functions.ILike(s.Name, $"%{term}%"))
                        : query.Where(s => s.Name.Contains(term, StringComparison.OrdinalIgnoreCase));
                }

                query = query.OrderByDescending(s => s.StartDate);

                int totalCount = await query.CountAsync();

                var items = await query
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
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
                    .ToListAsync();

                var pagination = new Pagination(pageNumber, pageSize, totalCount);
                return PagedResult<SearchSemesterDto>.Success(items, pagination);
            }
            catch (Exception ex)
            {
                return PagedResult<SearchSemesterDto>.Failure($"Failed to search semesters: {ex.Message}");
            }
        }
        #endregion

        #region Search Session
        public async Task<PagedResult<SearchClassSessionDto>> SearchSessionAsync(SearchDto searchRequest, int pageNumber = 1, int pageSize = 10, long? semesterId = null, long? moduleId = null)
        {
            try
            {
                var query = _context.TblSessions
                    .AsNoTracking()
                    .Where(s => !s.IsDeleted && (s.Module == null || !s.Module.IsDeleted) && (s.Semester == null || !s.Semester.IsDeleted));

                if (_httpContextAccessor?.HttpContext != null && !IsAdmin)
                {
                    if (CurrentUserId.HasValue)
                    {
                        query = query.Where(s => s.UserId == CurrentUserId.Value);
                    }
                    else
                    {
                        return PagedResult<SearchClassSessionDto>.Success(new List<SearchClassSessionDto>(), new Pagination(pageNumber, pageSize, 0));
                    }
                }

                if (semesterId.HasValue) query = query.Where(s => s.SemesterId == semesterId.Value);
                if (moduleId.HasValue) query = query.Where(s => s.ModuleId == moduleId.Value);

                if (searchRequest != null && !string.IsNullOrWhiteSpace(searchRequest.Name))
                {
                    var term = searchRequest.Name.Trim();
                    if (_context.Database.IsNpgsql())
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

                int totalCount = await query.CountAsync();

                var items = await query
                    .OrderBy(s => s.StartDatetime)
                    .Skip((pageNumber - 1) * pageSize)
                    .Take(pageSize)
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
                        MagicLinkToken = Guid.Empty, // Sanitized: do not leak magic link token via search
                        GoogleEventId = s.GoogleEventId
                    })
                    .ToListAsync();

                var pagination = new Pagination(pageNumber, pageSize, totalCount);
                return PagedResult<SearchClassSessionDto>.Success(items, pagination);
            }
            catch (Exception ex)
            {
                return PagedResult<SearchClassSessionDto>.Failure($"Failed to search class sessions: {ex.Message}");
            }
        }
        #endregion
    }
}



