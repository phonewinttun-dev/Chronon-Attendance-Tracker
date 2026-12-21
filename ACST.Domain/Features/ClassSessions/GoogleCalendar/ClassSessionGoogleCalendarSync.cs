namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService
{
    public async Task SyncGoogleCalendarEventAsync(long sessionId, CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        /*
        var sessionData = await _context.TblSessions
            .AsNoTracking()
            .Where(s => s.Id == sessionId && !s.IsDeleted)
            .Select(s => new
            {
                s.StartDatetime,
                s.EndDatetime,
                s.MagicLinkToken,
                ModuleName = s.Module.Name
            })
            .FirstOrDefaultAsync();

        if (sessionData == null) return;

        var baseUrl = _configuration?["BaseUrl"] ?? "https://localhost:7119";
        var description = $"Module: {sessionData.ModuleName}\n\nMark Attendance: {baseUrl.TrimEnd('/')}/api/ClassSessions/magic-link/{sessionData.MagicLinkToken}";

        var googleResult = await _googleCalendarService.CreateEventAsync(
            sessionData.ModuleName,
            sessionData.StartDatetime,
            sessionData.EndDatetime,
            description,
            sessionData.MagicLinkToken);

        if (googleResult.IsSuccess)
        {
            await _context.TblSessions
                .Where(s => s.Id == sessionId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(s => s.GoogleEventId, googleResult.Data));
        }
        */
    }
}
