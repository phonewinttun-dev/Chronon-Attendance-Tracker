using ACST.Domain.DTOs.Holiday;
using ACST.Shared;

namespace ACST.Domain.Features.GoogleCalendar;

public interface IGoogleCalendarService
{
    Task<Result<string>> CreateEventAsync(string title, DateTime startUtc, DateTime endUtc, string description, Guid sessionToken, CancellationToken cancellationToken = default);
    Task<Result> UpdateEventStatusAsync(string googleEventId, string status, CancellationToken cancellationToken = default);
    Task<Result> DeleteEventAsync(string googleEventId, CancellationToken cancellationToken = default);
    Task<Result<List<HolidayDto>>> FetchHolidaysAsync(string holidayCalendarId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default);

    // Connection Management
    Task<Result<bool>> IsConnectedAsync(CancellationToken cancellationToken = default);
    Task<Result<string>> GetAuthorizationUrlAsync(string redirectUri, string? state, CancellationToken cancellationToken = default);
    Task<Result> ExchangeCodeAndStoreTokenAsync(string code, string redirectUri, CancellationToken cancellationToken = default);
    Task<Result> DisconnectAsync(CancellationToken cancellationToken = default);
}
