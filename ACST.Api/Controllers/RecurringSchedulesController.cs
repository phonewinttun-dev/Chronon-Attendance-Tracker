using ACST.Api.Middleware;
using ACST.Domain.DTOs.RecurringSchedule;
using ACST.Domain.Features.RecurringSchedules;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/modules/{moduleId}/recurring-schedules")]
[ApiController]
public sealed class RecurringSchedulesController(IRecurringScheduleService scheduleService) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.RecurringSchedules.View)]
    public async Task<IActionResult> GetByModule(long moduleId, CancellationToken cancellationToken = default)
    {
        var result = await scheduleService.GetSchedulesByModuleAsync(moduleId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("{semesterId}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Create(long moduleId, long semesterId, [FromBody] CreateRecurringScheduleRequest request, CancellationToken cancellationToken = default)
    {
        var result = await scheduleService.CreateScheduleAsync(moduleId, semesterId, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPut("~/api/recurring-schedules/{id}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateRecurringScheduleRequest request, CancellationToken cancellationToken = default)
    {
        var result = await scheduleService.UpdateScheduleAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("~/api/recurring-schedules/{id}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken = default)
    {
        var result = await scheduleService.DeleteScheduleAsync(id, cancellationToken);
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
