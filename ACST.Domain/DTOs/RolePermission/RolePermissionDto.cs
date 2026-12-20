namespace ACST.Domain.DTOs.RolePermission;

public sealed record RoleResponse
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
}

public sealed record PermissionResponse
{
    public int PermissionId { get; set; }
    public string PermissionName { get; set; } = string.Empty;
}

public sealed record RolePermissionsResponse
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public List<PermissionResponse> Permissions { get; set; } = new();
}

public sealed record SetRolePermissionsRequest
{
    public List<int> PermissionIds { get; set; } = new();
}

public sealed record CreateRoleRequest
{
    public string RoleName { get; set; } = string.Empty;
}
