using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ACST.Domain.DTOs.Holiday;
using ACST.Shared;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.GoogleCalendar;

public sealed class DisabledGoogleCalendarService : IGoogleCalendarService
{
    private readonly ILogger<DisabledGoogleCalendarService> _logger;

    public DisabledGoogleCalendarService(ILogger<DisabledGoogleCalendarService> logger)
    {
        _logger = logger;
    }

    #region CreateEvent

    public Task<Result<string>> CreateEventAsync(string title, DateTime startUtc, DateTime endUtc, string description, Guid sessionToken, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DisabledGoogleCalendarService: Google Calendar integration is disabled. Simulated event creation for: {Title}", title);
        
        var dummyEventId = $"mock_google_event_{Guid.NewGuid():N}";
        return Task.FromResult(Result<string>.Success(dummyEventId, "Mock event created successfully."));
    }

    #endregion

    #region UpdateEvent

    public Task<Result> UpdateEventStatusAsync(string googleEventId, string status, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DisabledGoogleCalendarService: Google Calendar integration is disabled. Simulated event status update for: {EventId} to {Status}", googleEventId, status);
        return Task.FromResult(Result.Success("Mock event updated successfully."));
    }

    #endregion

    #region DeleteEvent

    public Task<Result> DeleteEventAsync(string googleEventId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DisabledGoogleCalendarService: Google Calendar integration is disabled. Simulated event deletion for: {EventId}", googleEventId);
        return Task.FromResult(Result.Success("Mock event deleted successfully."));
    }

    public Task<Result<List<HolidayDto>>> FetchHolidaysAsync(string holidayCalendarId, DateTime startUtc, DateTime endUtc, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("DisabledGoogleCalendarService: Google Calendar integration is disabled. Fetching holidays is disallowed.");
        return Task.FromResult(Result<List<HolidayDto>>.Failure("Google Calendar integration is disabled."));
    }

    #endregion

    #region Connection Management

    public Task<Result<bool>> IsConnectedAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result<bool>.Success(false, "Google Calendar integration is disabled."));
    }

    public Task<Result<string>> GetAuthorizationUrlAsync(string redirectUri, string? state, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result<string>.Failure("Google Calendar integration is disabled."));
    }

    public Task<Result> ExchangeCodeAndStoreTokenAsync(string code, string redirectUri, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result.Failure("Google Calendar integration is disabled."));
    }

    public Task<Result> DisconnectAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result.Failure("Google Calendar integration is disabled."));
    }

    #endregion
}
