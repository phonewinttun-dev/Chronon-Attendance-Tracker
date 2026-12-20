using ACST.Api.Middleware;
using ACST.Domain.Features.Analytics;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers.Analytics;

[Authorize]
[Route("api/[controller]")]
[ApiController]
[HasPermission(Permissions.Analytics.View)]
public sealed class AnalyticsController(IAnalyticsService analyticsService) : ControllerBase
{
    [HttpGet("overall/{semesterId}")]
    public async Task<IActionResult> GetOverall(long semesterId, CancellationToken cancellationToken = default)
    {
        var result = await analyticsService.GetOverallAnalyticsAsync(semesterId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("modules/{moduleId}/{semesterId}")]
    public async Task<IActionResult> GetByModule(long moduleId, long semesterId, CancellationToken cancellationToken = default)
    {
        var result = await analyticsService.GetModuleAnalyticsAsync(moduleId, semesterId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("/api/semesters/{id}/dashboard/summary")]
    public async Task<IActionResult> GetDashboardSummary(long id, CancellationToken cancellationToken = default)
    {
        var result = await analyticsService.GetDashboardSummaryAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("/api/semesters/{id}/dashboard/daily-weekly")]
    public async Task<IActionResult> GetDashboardDailyWeekly(long id, [FromQuery] int? month = null, CancellationToken cancellationToken = default)
    {
        var result = await analyticsService.GetDashboardDailyWeeklyAsync(id, month, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("/api/semesters/{id}/dashboard/modules")]
    public async Task<IActionResult> GetDashboardModules(long id, [FromQuery] int? month = null, CancellationToken cancellationToken = default)
    {
        var result = await analyticsService.GetDashboardModulesAsync(id, month, cancellationToken);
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
