using System.Net;
using ACST.Api.Middleware;
using ACST.Domain.DTOs.ClassSession;
using ACST.Domain.Features.ClassSessions;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public sealed class ClassSessionsController(IClassSessionService sessionService) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.ClassSessions.View)]
    public async Task<IActionResult> Get([FromQuery] GetClassSessionsRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.GetSessionsAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("{id}")]
    [HasPermission(Permissions.ClassSessions.View)]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.GetSessionByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("generate")]
    [HasPermission(Permissions.ClassSessions.Manage)]
    public async Task<IActionResult> Generate([FromBody] GenerateSessionsRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.GenerateSessionsAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPatch("{id}/status")]
    [HasPermission(Permissions.ClassSessions.Manage)]
    public async Task<IActionResult> UpdateStatus(long id, [FromBody] UpdateSessionStatusRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.UpdateSessionStatusAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPatch("bulk-status")]
    [HasPermission(Permissions.ClassSessions.Manage)]
    public async Task<IActionResult> BulkUpdateStatus([FromBody] BulkUpdateSessionStatusRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.BulkUpdateSessionStatusAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPut("{id}")]
    [HasPermission(Permissions.ClassSessions.Manage)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateClassSessionRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.UpdateSessionAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.ClassSessions.Delete)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.DeleteSessionAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    // Public Magic Link Endpoint
    [HttpGet("magic-link/{token}")]
    [AllowAnonymous]
    [EnableRateLimiting("magic-link-policy")]
    public async Task<IActionResult> MagicLink(Guid token, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.MarkAttendanceWithMagicLinkAsync(token, cancellationToken);

        string title = WebUtility.HtmlEncode(result.IsSuccess ? "Success" : "Error");
        string message = WebUtility.HtmlEncode(result.IsSuccess ? result.Data ?? string.Empty : result.Message);
        string color = result.IsSuccess ? "#98d68b" : (result.Message == "Already marked as present." ? "#b4cea9" : "#ffb4ab");
        string bgColor = "#11140f";

        var html = $@"
        <!DOCTYPE html>
        <html lang='en'>
        <head>
            <meta charset='UTF-8'>
            <meta name='viewport' content='width=device-width, initial-scale=1.0'>
            <title>{title}</title>
            <style>
                body {{ background-color: {bgColor}; color: #e1e3db; font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; display: flex; justify-content: center; align-items: center; height: 100vh; margin: 0; }}
                .card {{ background-color: #1d211b; border: 1px solid #3c3e3a; padding: 40px; border-radius: 12px; text-align: center; max-width: 400px; }}
                h2 {{ color: {color}; margin-top: 0; }}
                p {{ color: #c1c9ba; font-size: 16px; }}
            </style>
        </head>
        <body>
            <div class='card'>
                <h2>{title}</h2>
                <p>{message}</p>
            </div>
        </body>
        </html>";

        return Content(html, "text/html");
    }

    [HttpPost("attendance")]
    [HasPermission(Permissions.ClassSessions.Manage)]
    public async Task<IActionResult> MarkAttendance([FromBody] DashboardAttendanceRequest request, CancellationToken cancellationToken = default)
    {
        var result = await sessionService.UpdateSessionStatusAsync(request.SessionId, new UpdateSessionStatusRequest { Status = request.Status }, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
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
