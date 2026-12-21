namespace ACST.Shared;

public static class DevCode
{
    public const int DefaultPageNumber = 1;
    public const int DefaultPageSize = 10;
    public const int MaxPageSize = 100;

    public static int NormalizePageNumber(this int pageNumber)
        => pageNumber < 1 ? DefaultPageNumber : pageNumber;

    public static int NormalizePageSize(this int pageSize, int maxPageSize = MaxPageSize)
        => pageSize <= 0 ? DefaultPageSize : Math.Min(pageSize, maxPageSize);

    public static int GetSkipCount(this int pageNumber, int pageSize)
        => (pageNumber.NormalizePageNumber() - 1) * pageSize.NormalizePageSize();

    public static IQueryable<T> Paginate<T>(this IQueryable<T> query, int pageNumber, int pageSize)
    {
        var normalizedPageNumber = pageNumber.NormalizePageNumber();
        var normalizedPageSize = pageSize.NormalizePageSize();
        return query.Skip((normalizedPageNumber - 1) * normalizedPageSize).Take(normalizedPageSize);
    }

    public static string NormalizeEmail(this string email)
        => email.Trim().ToLowerInvariant();
}

public record CurrentUserContext
{
    public const string ContextItemKey = "CurrentUserContext";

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
