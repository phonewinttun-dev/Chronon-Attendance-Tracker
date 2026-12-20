using ACST.Domain.DTOs.RolePermission;
using ACST.Shared;

namespace ACST.Domain.Features.RolePermission;

public interface IRolePermissionService
{
    Task<Result<List<RoleResponse>>> GetRolesAsync(CancellationToken cancellationToken = default);
    Task<Result<List<PermissionResponse>>> GetPermissionsAsync(CancellationToken cancellationToken = default);
    Task<Result<RolePermissionsResponse>> GetRolePermissionsAsync(int roleId, CancellationToken cancellationToken = default);
    Task<Result> SetRolePermissionsAsync(int roleId, SetRolePermissionsRequest request, CancellationToken cancellationToken = default);
    Task<Result<RoleResponse>> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default);
}
