using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    private async Task<Result<TblSession>> ValidateUpdateSessionAsync(
        long id,
        UpdateClassSessionRequest request,
        CancellationToken cancellationToken)
    {
        if (request is null)
        {
            _logger.LogWarning("[ACST.Domain] UpdateSessionAsync => Validation failed: request is null");
            return Result<TblSession>.Validation("Request cannot be null.");
        }

        var session = await _context.TblSessions
            .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

        if (session is null || !CanAccess(session.UserId))
        {
            return Result<TblSession>.NotFound("Session not found.");
        }

        // if (DateTime.UtcNow > session.StartDatetime.AddHours(24))
        // {
        //     return Result<TblSession>.Validation("Attendance status cannot be changed after 24 hours.");
        // }

        var moduleExists = await _context.TblModules
            .AnyAsync(m => m.Id == request.ModuleId && !m.IsDeleted && m.UserId == session.UserId, cancellationToken);

        if (!moduleExists)
        {
            return Result<TblSession>.NotFound("Module not found.");
        }

        return Result<TblSession>.Success(session);
    }
}
