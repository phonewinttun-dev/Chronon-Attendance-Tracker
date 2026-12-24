using ACST.Api.Controllers;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.Features.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class AdminEndpointTests
{
    [Theory]
    [Trait("Category", "security")]
    [InlineData(typeof(AuthController), nameof(AuthController.DeleteUser))]
    [InlineData(typeof(RolePermissionController), nameof(RolePermissionController.SetRolePermissions))]
    [InlineData(typeof(RolePermissionController), nameof(RolePermissionController.CreateRole))]
    public void Endpoint_RequiresAdminRole(Type controller, string action)
    {
        // Arrange
        var method = controller.GetMethod(action)!;

        // Act
        var roles = method.GetCustomAttributes(typeof(AuthorizeAttribute), false).Cast<AuthorizeAttribute>().Select(attribute => attribute.Roles);

        // Assert
        Assert.Contains("Admin", roles);
    }

    [Theory]
    [Trait("Category", "security")]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task DeleteUser_BlocksOnlyTheCallersOwnAccount(int targetId, bool isBlocked)
    {
        // Arrange
        using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        context.TblUsers.AddRange(new TblUser { UserId = 1, DeleteFlag = false }, new TblUser { UserId = 2, DeleteFlag = false });
        await context.SaveChangesAsync();
        var configuration = new ConfigurationBuilder().Build();
        var controller = new AuthController(new AuthService(context, new TokenService(configuration), configuration), null!)
        {
            ControllerContext = new ControllerContext { HttpContext = TestUser.Accessor(1, "Admin").HttpContext! }
        };

        // Act
        var result = await controller.DeleteUser(targetId);

        // Assert
        Assert.Equal(isBlocked ? StatusCodes.Status400BadRequest : StatusCodes.Status200OK, Assert.IsAssignableFrom<ObjectResult>(result).StatusCode);
        Assert.Equal(!isBlocked, (await context.TblUsers.SingleAsync(user => user.UserId == targetId)).DeleteFlag);
    }
}
