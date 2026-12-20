using ACST.Api.Middleware;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Domain.Features.Holidays;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/google-auth")]
[Route("api/googlecalendar")]
[ApiController]
public sealed class GoogleCalendarController(
    IGoogleCalendarService calendarService,
    IHolidayService holidayService,
    IConfiguration configuration,
    ILogger<GoogleCalendarController> logger) : ControllerBase
{
    [HttpGet("status")]
    [HasPermission(Permissions.GoogleCalendar.Manage)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken = default)
    {
        bool isEnabled = calendarService is not DisabledGoogleCalendarService;
        bool isConnected = false;

        if (isEnabled)
        {
            var connectedResult = await calendarService.IsConnectedAsync(cancellationToken);
            isConnected = connectedResult.IsSuccess && connectedResult.Data;
        }

        return Ok(Result<object>.Success(new { IsEnabled = isEnabled, IsConnected = isConnected }));
    }

    [HttpGet("connect")]
    [HasPermission(Permissions.GoogleCalendar.Manage)]
    public async Task<IActionResult> Connect([FromQuery] string? redirectUrl, CancellationToken cancellationToken = default)
    {
        if (calendarService is DisabledGoogleCalendarService)
        {
            return BadRequest(Result.Failure("Google Calendar integration is disabled."));
        }

        var redirectUri = $"{Request.Scheme}://{Request.Host}/api/google-auth/callback";
        var authUrlResult = await calendarService.GetAuthorizationUrlAsync(redirectUri, redirectUrl, cancellationToken);

        if (!authUrlResult.IsSuccess || authUrlResult.Data is not { } authUrl)
        {
            return MapError(authUrlResult);
        }

        return Redirect(authUrl);
    }

    [HttpGet("callback")]
    [AllowAnonymous]
    public async Task<IActionResult> Callback(
        [FromQuery] string code,
        [FromQuery] string? state,
        [FromQuery] string? error,
        CancellationToken cancellationToken = default)
    {
        if (calendarService is DisabledGoogleCalendarService)
        {
            return BadRequest(Result.Failure("Google Calendar integration is disabled."));
        }

        if (!string.IsNullOrEmpty(error))
        {
            return BadRequest(Result.Validation($"Authorization failed: {error}"));
        }

        if (string.IsNullOrEmpty(code))
        {
            return BadRequest(Result.Validation("Authorization code is missing."));
        }

        var redirectUri = $"{Request.Scheme}://{Request.Host}/api/google-auth/callback";
        var exchangeResult = await calendarService.ExchangeCodeAndStoreTokenAsync(code, redirectUri, cancellationToken);

        if (!exchangeResult.IsSuccess)
        {
            return MapError(exchangeResult);
        }

        try
        {
            var holidayCalendarId = configuration["GoogleCalendar:HolidayCalendarId"] ?? "en.mm#holiday@group.v.calendar.google.com";
            var currentYear = DateTime.UtcNow.Year;
            var startDate = new DateOnly(currentYear, 1, 1);
            var endDate = new DateOnly(currentYear, 12, 31);

            logger.LogInformation("Auto-importing holidays for {Year} from calendar {CalendarId} after successful OAuth connection.", currentYear, holidayCalendarId);
            await holidayService.ImportGoogleCalendarHolidaysAsync(holidayCalendarId, startDate, endDate, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to automatically import holidays on Google Calendar connection callback.");
        }

        if (state is { Length: > 0 } localState && Url.IsLocalUrl(localState))
        {
            return Redirect(localState);
        }

        return Content("<html><body style='font-family: sans-serif; text-align: center; padding-top: 50px; background-color: #0f172a; color: #f8fafc;'>" +
                       "<h3>Google Calendar authorized successfully!</h3>" +
                       "<p>You can close this window now.</p></body></html>", "text/html");
    }

    [HttpPost("disconnect")]
    [HasPermission(Permissions.GoogleCalendar.Manage)]
    public async Task<IActionResult> Disconnect(CancellationToken cancellationToken = default)
    {
        if (calendarService is DisabledGoogleCalendarService)
        {
            return BadRequest(Result.Failure("Google Calendar integration is disabled."));
        }

        var result = await calendarService.DisconnectAsync(cancellationToken);
        return result.IsSuccess ? Ok(Result.Success("Disconnected successfully.")) : MapError(result);
    }

    private IActionResult MapError(Result result) => result.ErrorType switch
    {
        ErrorType.Validation => BadRequest(result),
        ErrorType.Unauthorized => Unauthorized(result),
        ErrorType.Forbidden => StatusCode(StatusCodes.Status403Forbidden, result),
        ErrorType.NotFound => NotFound(result),
        ErrorType.Conflict => Conflict(result),
        ErrorType.SystemError => StatusCode(StatusCodes.Status500InternalServerError, result),
        _ => BadRequest(result)
    };
}
