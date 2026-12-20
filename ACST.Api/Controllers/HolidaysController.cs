using ACST.Api.Middleware;
using ACST.Domain.DTOs.Holiday;
using ACST.Domain.Features.Holidays;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public sealed class HolidaysController(IHolidayService holidayService) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Holidays.View)]
    public async Task<IActionResult> GetAll([FromQuery] int? pageNumber, [FromQuery] int? pageSize, CancellationToken cancellationToken = default)
    {
        var result = await holidayService.GetAllHolidaysAsync(pageNumber, pageSize, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost]
    [HasPermission(Permissions.Holidays.Manage)]
    public async Task<IActionResult> Create([FromBody] CreateHolidayRequest request, CancellationToken cancellationToken = default)
    {
        var result = await holidayService.CreateHolidayAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("import-google")]
    [HasPermission(Permissions.Holidays.Manage)]
    public async Task<IActionResult> ImportGoogleHolidays([FromBody] ImportGoogleHolidaysRequest request, CancellationToken cancellationToken = default)
    {
        var result = await holidayService.ImportGoogleCalendarHolidaysAsync(request.CalendarId, request.StartDate, request.EndDate, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.Holidays.Manage)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken = default)
    {
        var result = await holidayService.DeleteHolidayAsync(id, cancellationToken);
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
