using ACST.Api.Middleware;
using ACST.Domain.DTOs.Module;
using ACST.Domain.Features.Modules;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public sealed class ModulesController(IModuleService moduleService) : ControllerBase
{
    [HttpGet]
    [HasPermission(Permissions.Modules.View)]
    public async Task<IActionResult> GetAll([FromQuery] PaginationRequest request, long? semesterId = null, CancellationToken cancellationToken = default)
    {
        var result = await moduleService.GetAllModulesAsync(request, semesterId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("{id}")]
    [HasPermission(Permissions.Modules.View)]
    public async Task<IActionResult> GetById(long id, CancellationToken cancellationToken = default)
    {
        var result = await moduleService.GetModuleByIdAsync(id, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost]
    [HasPermission(Permissions.Modules.Create)]
    public async Task<IActionResult> Create([FromBody] CreateModuleRequest request, CancellationToken cancellationToken = default)
    {
        var result = await moduleService.CreateModuleAsync(request, cancellationToken);
        return result.IsSuccess ? CreatedAtAction(nameof(GetById), new { id = result.Data?.Id }, result) : MapError(result);
    }

    [HttpPut("{id}")]
    [HasPermission(Permissions.Modules.Update)]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateModuleRequest request, CancellationToken cancellationToken = default)
    {
        var result = await moduleService.UpdateModuleAsync(id, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("{id}")]
    [HasPermission(Permissions.Modules.Delete)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken = default)
    {
        var result = await moduleService.DeleteModuleAsync(id, cancellationToken);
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
