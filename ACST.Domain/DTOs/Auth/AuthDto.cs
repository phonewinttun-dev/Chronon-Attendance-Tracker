using System.Text.Json.Serialization;
using ACST.Shared;
using Mediator;

namespace ACST.Domain.DTOs.Auth;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum OtpPurpose
{
    VerifyEmail,
    ResetPassword
}

public static class AuthMessages
{
    public const string EmailNotVerified = "Please verify your email before signing in.";
    public const string CodeInvalid = "This code is no longer valid. Please request a new one.";
    public const string VerificationInvalid = "The email, password or code is not correct. If you signed up more than once, use your latest password or register again.";
    public const string ForgotPasswordSent = "If an account exists for this email, a code has been sent.";
    public const string SendFailed = "We could not send the code. Please try again.";
}

public sealed record RegisterRequest : IRequest<Result<RegisterResponse>>
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? MobileNum { get; set; }
    public int RoleId { get; set; }
}

public sealed record RegisterResponse
{
    public string Email { get; set; } = string.Empty;
    public bool RequiresVerification { get; set; }
}

public sealed record VerifyEmailRequest : IRequest<Result<LoginResponse>>
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
}

public sealed record ResendOtpRequest : IRequest<Result>
{
    public string Email { get; set; } = string.Empty;
    public OtpPurpose Purpose { get; set; }
}

public sealed record ForgotPasswordRequest : IRequest<Result>
{
    public string Email { get; set; } = string.Empty;
}

public sealed record ResetPasswordRequest : IRequest<Result>
{
    public string Email { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}

public sealed record LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}

public sealed record LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string RoleName { get; set; } = string.Empty;
    public List<string> Permissions { get; set; } = new();
}

public sealed record RefreshTokenRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed record LogoutRequest
{
    public string RefreshToken { get; set; } = string.Empty;
}

public sealed record UpdateProfileRequest
{
    public string FullName { get; set; } = string.Empty;
    public string? MobileNum { get; set; }
}

public sealed record UserAccountResponse
{
    public int UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? MobileNum { get; set; }
    public int? RoleId { get; set; }
    public string? RoleName { get; set; }
    public DateTime? CreatedAt { get; set; }
}

