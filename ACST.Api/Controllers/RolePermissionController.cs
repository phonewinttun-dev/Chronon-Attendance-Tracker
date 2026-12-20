using ACST.Api.Middleware;
using ACST.Domain.DTOs.RolePermission;
using ACST.Domain.Features.RolePermission;
using ACST.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ACST.Api.Controllers;

[Authorize]
[Route("api/[controller]")]
[ApiController]
public sealed class RolePermissionController(IRolePermissionService rolePermissionService) : ControllerBase
{
    [HttpGet("roles")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.GetRolesAsync(cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("permissions")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetPermissions(CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.GetPermissionsAsync(cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("roles/{roleId}/permissions")]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetRolePermissions(int roleId, CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.GetRolePermissionsAsync(roleId, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("roles/{roleId}/permissions")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> SetRolePermissions(int roleId, [FromBody] SetRolePermissionsRequest request, CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.SetRolePermissionsAsync(roleId, request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("roles")]
    [HasPermission(Permissions.Roles.Manage)]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var result = await rolePermissionService.CreateRoleAsync(request, cancellationToken);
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
