using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    private async Task PersistUpdatedSessionAsync(
        TblSession session,
        UpdateClassSessionRequest request,
        CancellationToken cancellationToken)
    {
        session.ModuleId = request.ModuleId;
        session.SessionDate = request.SessionDate;
        session.StartDatetime = DateTime.SpecifyKind(request.StartDatetime, DateTimeKind.Utc);
        session.EndDatetime = DateTime.SpecifyKind(request.EndDatetime, DateTimeKind.Utc);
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
        else if (oldStatus == "Cancelled" && request.Status != "Cancelled" && !string.IsNullOrEmpty(session.GoogleEventId))
        {
            if (_backgroundJobClient is not null)
            {
                _backgroundJobClient.Enqueue<IGoogleCalendarService>(service =>
                    service.UpdateEventStatusAsync(session.GoogleEventId, "Confirmed"));
            }
            else
            {
                await _googleCalendarService.UpdateEventStatusAsync(session.GoogleEventId, "Confirmed");
            }
        }
        */
    }
}
