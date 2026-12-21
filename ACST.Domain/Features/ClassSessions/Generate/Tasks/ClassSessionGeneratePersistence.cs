using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.ClassSession;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    private async Task<int> PersistGeneratedSessionsAsync(
        GenerateSessionsRequest request,
        List<TblSession> newSessions,
        CancellationToken cancellationToken)
    {
        if (newSessions.Count == 0)
        {
            return 0;
        }

        _context.TblSessions.AddRange(newSessions);
        await _context.SaveChangesAsync(cancellationToken);

        /*
        if (request.SyncWithGoogleCalendar)
        {
            foreach (var session in newSessions)
            {
                if (_backgroundJobClient is not null)
                {
                    _backgroundJobClient.Enqueue<IClassSessionService>(service =>
                        service.SyncGoogleCalendarEventAsync(session.Id));
                }
                else
                {
                    await SyncGoogleCalendarEventAsync(session.Id);
                }
            }
        }
        */

        return newSessions.Count;
    }
}
