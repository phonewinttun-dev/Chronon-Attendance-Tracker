using ACST.Api.Middleware;
using ACST.Domain.DTOs.Semester;
using ACST.Domain.Features.Semesters;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public sealed class SemestersController(ISemesterService semesterService) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Semesters.View)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationRequest request, CancellationToken cancellationToken = default)
    {
        var result = await semesterService.GetAllSemestersAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("{id}")]
    [HasPermission(Permissions.Semesters.View)]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken = default)
    {
        var result = await semesterService.GetSemesterByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost]
    [HasPermission(Permissions.Semesters.Create)]
    public async Task<IActionResult> Create([FromBody] CreateSemesterRequest request, CancellationToken cancellationToken = default)
    {
        var result = await semesterService.CreateSemesterAsync(request, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(GetById), new { id = result.Data?.Id }, result) : MapError(result);
    }

    [HttpPatch("{id}")]
    [HasPermission(Permissions.Semesters.Update)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateSemesterRequest request, CancellationToken cancellationToken = default)
    {
        var result = await semesterService.UpdateSemesterAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.Semesters.Delete)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken = default)
    {
        var result = await semesterService.DeleteSemesterAsync(id, cancellationToken);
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
