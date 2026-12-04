using System.Security.Claims;

namespace ACST.Api.Middleware;

public class UserContextMiddleware
{
    public const string ContextItemKey = "CurrentUserContext";
    private readonly RequestDelegate _next;

    public UserContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var user = context.User;

            int? userId = null;
            var idClaim = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (int.TryParse(idClaim, out var parsedId))
            {
                userId = parsedId;
            }

            var email = user.FindFirst(ClaimTypes.Email)?.Value ?? string.Empty;
            var fullName = user.FindFirst(ClaimTypes.Name)?.Value ?? string.Empty;
            var role = user.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;

            var permissions = user.FindAll("permission")
                .Select(c => c.Value)
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();

            var userContext = new CurrentUserContext
            {
                UserId = userId,
                Email = email,
                FullName = fullName,
                Role = role,
                Permissions = permissions
            };

            context.Items[ContextItemKey] = userContext;
        }

        await _next(context);
    }
}
