using System.Security.Claims;
using ACST.Api.Middleware;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ACST.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
[EnableRateLimiting("auth-policy")]
public sealed class AuthController(IAuthService authService, IMediator mediator) : ControllerBase
{
    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("resend-otp")]
    public async Task<IActionResult> ResendOtp([FromBody] ResendOtpRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("forgot-password")]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken = default)
    {
        var result = await mediator.Send(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken = default)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        if (result.IsFailure)
        {
            if (result.Message == AuthMessages.EmailNotVerified)
            {
                return StatusCode(StatusCodes.Status403Forbidden, result);
            }
            return MapError(result);
        }
        return Ok(result);
    }

    [HttpPost("refresh-token")]
    [EnableRateLimiting("session-policy")]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var result = await authService.RefreshTokenAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpPost("logout")]
    [EnableRateLimiting("session-policy")]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest request, CancellationToken cancellationToken = default)
    {
        var result = await authService.LogoutAsync(request, cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpGet("users")]
    [Authorize]
    [HasPermission(Permissions.Roles.View)]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken = default)
    {
        var result = await authService.GetAllUsersAsync(cancellationToken);
        return result.IsSuccess ? Ok(result) : MapError(result);
    }

    [HttpDelete("users/{userId}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteUser(int userId, CancellationToken cancellationToken = default)
    {
        if (User.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString())
        {
            return MapError(Result.Validation("You cannot delete your own account."));
        }

        var result = await authService.DeleteUserAsync(userId, cancellationToken);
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
