using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result> BulkUpdateSessionStatusAsync(
        BulkUpdateSessionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.SessionIds is null || request.SessionIds.Count == 0)
        {
            _logger.LogWarning("[ACST.Domain] BulkUpdateSessionStatusAsync => Validation failed: no session IDs provided");
            return Result.Validation("No session IDs provided.");
        }

        try
        {
            var user = CurrentUser;
            if (user is null || !user.IsAuthenticated)
            {
                return Result.Unauthorized("Unauthorized access.");
            }

            var query = _context.TblSessions
                .Where(s => request.SessionIds.Contains(s.Id) && !s.IsDeleted);

            if (!user.IsAdmin)
            {
                query = query.Where(s => s.UserId == user.UserId);
            }

            int updatedCount;
            if (_context.Database.IsRelational())
            {
                updatedCount = await query
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.Status, request.Status), cancellationToken);
            }
            else
            {
                var sessions = await query.ToListAsync(cancellationToken);
                foreach (var session in sessions)
                {
                    session.Status = request.Status;
                }

                await _context.SaveChangesAsync(cancellationToken);
                updatedCount = sessions.Count;
            }

            if (updatedCount == 0)
            {
                return Result.NotFound("No matching sessions found.");
            }

            return Result.Success($"Successfully updated {updatedCount} session(s).");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] BulkUpdateSessionStatusAsync => Unexpected error");
            return Result.SystemError("Failed to bulk update session status due to an unexpected error.");
        }
    }
}
