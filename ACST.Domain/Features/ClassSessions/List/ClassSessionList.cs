using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result<PagedResult<ClassSessionDto>>> GetSessionsAsync(
        GetClassSessionsRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            _logger.LogWarning("[ACST.Domain] GetSessionsAsync => Validation failed: request is null");
            return Result<PagedResult<ClassSessionDto>>.Validation("Request cannot be null.");
        }

        try
        {
            var pageNumber = request.PageNumber.NormalizePageNumber();
            var pageSize = request.PageSize.NormalizePageSize();
            var query = ActiveSessions;

            if (request.SemesterId.HasValue)
            {
                query = query.Where(s => s.SemesterId == request.SemesterId.Value);
            }

            if (request.ModuleId.HasValue)
            {
                query = query.Where(s => s.ModuleId == request.ModuleId.Value);
            }

            if (request.StartDate.HasValue)
            {
                query = query.Where(s => s.SessionDate >= request.StartDate.Value);
            }

            if (request.EndDate.HasValue)
            {
                query = query.Where(s => s.SessionDate <= request.EndDate.Value);
            }

            if (!string.IsNullOrEmpty(request.Status))
            {
                query = query.Where(s => s.Status == request.Status);
            }

            if (request.DayOfWeek.HasValue)
            {
                query = query.Where(s => (int)s.SessionDate.DayOfWeek == request.DayOfWeek.Value);
            }

            var totalCount = await query.CountAsync(cancellationToken);
            if (totalCount == 0)
            {
                return Result<PagedResult<ClassSessionDto>>.Success(
                    PagedResult<ClassSessionDto>.Success([], new Pagination(pageNumber, pageSize, 0)));
            }

            var items = await query
                .OrderBy(s => s.StartDatetime)
                .Paginate(pageNumber, pageSize)
                .Select(s => new ClassSessionDto
                {
                    Id = s.Id,
                    RecurringScheduleId = s.RecurringScheduleId,
                    ModuleId = s.ModuleId,
                    ModuleName = s.Module.Name,
                    ModuleCode = s.Module.ModuleCode,
                    SemesterId = s.SemesterId,
                    SemesterName = s.Semester.Name,
                    SessionDate = s.SessionDate,
                    StartDatetime = s.StartDatetime,
                    EndDatetime = s.EndDatetime,
                    Status = s.Status,
                    MagicLinkToken = s.MagicLinkToken,
                    GoogleEventId = s.GoogleEventId
                })
                .ToListAsync(cancellationToken);

            var pagination = new Pagination(pageNumber, pageSize, totalCount);
            return Result<PagedResult<ClassSessionDto>>.Success(PagedResult<ClassSessionDto>.Success(items, pagination));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] GetSessionsAsync => Unexpected error");
            return Result<PagedResult<ClassSessionDto>>.SystemError("Failed to retrieve sessions due to an unexpected error.");
        }
    }

    public async Task<Result<ClassSessionDto>> GetSessionByIdAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var session = await ActiveSessions
                .Where(s => s.Id == id)
                .Select(s => new ClassSessionDto
                {
                    Id = s.Id,
                    RecurringScheduleId = s.RecurringScheduleId,
                    ModuleId = s.ModuleId,
                    ModuleName = s.Module.Name,
                    ModuleCode = s.Module.ModuleCode,
                    SemesterId = s.SemesterId,
                    SemesterName = s.Semester.Name,
                    SessionDate = s.SessionDate,
                    StartDatetime = s.StartDatetime,
                    EndDatetime = s.EndDatetime,
                    Status = s.Status,
                    MagicLinkToken = s.MagicLinkToken,
                    GoogleEventId = s.GoogleEventId
                })
                .FirstOrDefaultAsync(cancellationToken);

            if (session is null)
            {
                return Result<ClassSessionDto>.NotFound("Session not found.");
            }

            return Result<ClassSessionDto>.Success(session);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] GetSessionByIdAsync => Unexpected error for SessionId={SessionId}", id);
            return Result<ClassSessionDto>.SystemError("Failed to retrieve session due to an unexpected error.");
        }
    }
}
