namespace ACST.Api.Middleware;

/// <summary>
/// Lightweight in-memory representation of an authenticated user's context,
/// populated by UserContextMiddleware from validated ClaimsPrincipal.
/// </summary>
public record CurrentUserContext
{
    public int? UserId { get; init; }
    public string Email { get; init; } = string.Empty;
    public string FullName { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public IReadOnlyList<string> Permissions { get; init; } = Array.Empty<string>();

    public bool IsAuthenticated => UserId.HasValue;
    public bool IsAdmin => string.Equals(Role, "Admin", StringComparison.OrdinalIgnoreCase);

    public bool HasPermission(string permission) =>
        IsAdmin || Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);
}
