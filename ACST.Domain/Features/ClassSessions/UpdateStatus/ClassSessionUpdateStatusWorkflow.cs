using ACST.Domain.DTOs.ClassSession;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result> UpdateSessionStatusAsync(
        long id,
        UpdateSessionStatusRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            _logger.LogWarning("[ACST.Domain] UpdateSessionStatusAsync => Validation failed: request is null");
            return Result.Validation("Request cannot be null.");
        }

        try
        {
            var session = await _context.TblSessions
                .FirstOrDefaultAsync(s => s.Id == id && !s.IsDeleted, cancellationToken);

            if (session is null || !CanAccess(session.UserId))
            {
                return Result.NotFound("Session not found.");
            }

            // if (DateTime.UtcNow > session.StartDatetime.AddHours(24))
            // {
            //     return Result.Failure("Attendance status cannot be changed after 24 hours.");
            // }

            session.Status = request.Status;
            await _context.SaveChangesAsync(cancellationToken);

            /*
            if (request.Status == "Cancelled" && !string.IsNullOrEmpty(session.GoogleEventId))
            {
                if (_backgroundJobClient is not null)
                {
                    _backgroundJobClient.Enqueue<IGoogleCalendarService>(service =>
                        service.UpdateEventStatusAsync(session.GoogleEventId, "Cancelled"));
                }
                else
                {
                    await _googleCalendarService.UpdateEventStatusAsync(session.GoogleEventId, "Cancelled");
                }
            }
            */

            return Result.Success("Session status updated successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] UpdateSessionStatusAsync => Unexpected error for SessionId={SessionId}", id);
            return Result.SystemError("Failed to update session status due to an unexpected error.");
        }
    }
}
