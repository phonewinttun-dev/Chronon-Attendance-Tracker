using System.Security.Claims;
using ACST.Shared;
using Microsoft.AspNetCore.Http;

namespace ACST.Domain.Tests;

internal static class TestUser
{
    // Sets both the claims and the CurrentUserContext item, because services read one or the other.
    public static IHttpContextAccessor Accessor(int userId, string role = "User")
    {
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, role)], "test"))
        };
        httpContext.Items[CurrentUserContext.ContextItemKey] = new CurrentUserContext { UserId = userId, Role = role };
        return new HttpContextAccessor { HttpContext = httpContext };
    }
}
