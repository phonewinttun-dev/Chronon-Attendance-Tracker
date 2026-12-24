using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result> DeleteSessionAsync(
        long id,
        CancellationToken cancellationToken = default)
    {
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

            session.IsDeleted = true;
            session.DeletedByUser = true;
            await _context.SaveChangesAsync(cancellationToken);

            /*
            if (!string.IsNullOrEmpty(session.GoogleEventId))
            {
                if (_backgroundJobClient is not null)
                {
                    _backgroundJobClient.Enqueue<IGoogleCalendarService>(service =>
                        service.DeleteEventAsync(session.GoogleEventId));
                }
                else
                {
                    await _googleCalendarService.DeleteEventAsync(session.GoogleEventId);
                }
            }
            */

            return Result.Success("Session deleted successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] DeleteSessionAsync => Unexpected error for SessionId={SessionId}", id);
            return Result.SystemError("Failed to delete session due to an unexpected error.");
        }
    }
}
