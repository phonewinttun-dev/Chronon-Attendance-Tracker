using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    private async Task<Result<TblSemester>> ValidateGenerateSessionsAsync(
        GenerateSessionsRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            _logger.LogWarning("[ACST.Domain] GenerateSessionsAsync => Validation failed: request is null");
            return Result<TblSemester>.Validation("Request cannot be null.");
        }

        var semester = await _context.TblSemesters
            .FirstOrDefaultAsync(s => s.Id == request.SemesterId && !s.IsDeleted, cancellationToken);

        if (semester is null || !CanAccess(semester.UserId))
        {
            return Result<TblSemester>.NotFound("Semester not found.");
        }

        return Result<TblSemester>.Success(semester);
    }
}
