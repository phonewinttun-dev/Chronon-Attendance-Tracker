using System.Security.Claims;
using ACST.Shared;

namespace ACST.Api.Middleware;

public sealed class UserContextMiddleware
{
    public const string ContextItemKey = CurrentUserContext.ContextItemKey;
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

            List<string>? permissions = null;
            foreach (var claim in user.Claims)
            {
                if (claim.Type == "permission" && !string.IsNullOrWhiteSpace(claim.Value))
                {
                    permissions ??= new List<string>();
                    permissions.Add(claim.Value);
                }
            }

            var userContext = new CurrentUserContext
            {
                UserId = userId,
                Email = email,
                FullName = fullName,
                Role = role,
                Permissions = (IReadOnlyList<string>?)permissions ?? Array.Empty<string>()
            };

            context.Items[ContextItemKey] = userContext;
        }

        await _next(context);
    }
}
