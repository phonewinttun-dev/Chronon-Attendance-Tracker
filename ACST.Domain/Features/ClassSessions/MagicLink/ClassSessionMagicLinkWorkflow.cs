using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task<Result<string>> MarkAttendanceWithMagicLinkAsync(
        Guid token,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var session = await _context.TblSessions
                .FirstOrDefaultAsync(s => s.MagicLinkToken == token && !s.IsDeleted, cancellationToken);

            if (session is null)
            {
                return Result<string>.NotFound("Invalid attendance link.");
            }

            var nowUtc = DateTime.UtcNow;

            // Allow 15 mins before to 1 hour after
            var validFrom = session.StartDatetime.AddMinutes(-15);
            var validTo = session.EndDatetime.AddHours(1);

            if (nowUtc < validFrom || nowUtc > validTo)
            {
                return Result<string>.Validation("Outside of attendance window.");
            }

            // if (DateTime.UtcNow > session.StartDatetime.AddHours(24))
            // {
            //     return Result<string>.Failure("Attendance status cannot be changed after 24 hours.");
            // }

            if (session.Status == "Present")
            {
                return Result<string>.Success("Already marked as present.");
            }

            session.Status = "Present";
            await _context.SaveChangesAsync(cancellationToken);

            return Result<string>.Success("Attendance successfully marked.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[ACST.Domain] MarkAttendanceWithMagicLinkAsync => Unexpected error");
            return Result<string>.SystemError("Failed to process attendance link due to an unexpected error.");
        }
    }
}
