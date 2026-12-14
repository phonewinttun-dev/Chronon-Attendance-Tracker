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
public sealed class RecurringSchedulesController : ControllerBase
{
    private readonly IRecurringScheduleService _scheduleService;

    public RecurringSchedulesController(IRecurringScheduleService scheduleService)
    {
        _scheduleService = scheduleService;
    }

    [HttpGet]
    [HasPermission(Permissions.RecurringSchedules.View)]
    public async Task<IActionResult> GetByModule(long moduleId)
    {
        var result = await _scheduleService.GetSchedulesByModuleAsync(moduleId);
        return result.IsSuccess ? Ok(result) : BadRequest(result);
    }

    [HttpPost("{semesterId}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Create(long moduleId, long semesterId, [FromBody] CreateRecurringScheduleRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(Result.Failure("Invalid request parameters."));

        var result = await _scheduleService.CreateScheduleAsync(moduleId, semesterId, request);
        return result.IsSuccess ? Ok(result) : BadRequest(result);
    }

    [HttpPut("~/api/recurring-schedules/{id}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateRecurringScheduleRequest request)
    {
        if (!ModelState.IsValid)
            return BadRequest(Result.Failure("Invalid request parameters."));

        var result = await _scheduleService.UpdateScheduleAsync(id, request);
        return result.IsSuccess ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("~/api/recurring-schedules/{id}")]
    [HasPermission(Permissions.RecurringSchedules.Manage)]
    public async Task<IActionResult> Delete(long id)
    {
        var result = await _scheduleService.DeleteScheduleAsync(id);
        return result.IsSuccess ? Ok(result) : BadRequest(result);
    }
}
