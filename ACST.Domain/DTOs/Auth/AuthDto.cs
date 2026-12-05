using System.Text.Json.Serialization;
using ACST.Shared;
using Mediator;

namespace ACST.Domain.DTOs.Auth
{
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
        public const string ForgotPasswordSent = "If an account exists for this email, a code has been sent.";
        public const string SendFailed = "We could not send the code. Please try again.";
    }

    public class RegisterRequest : IRequest<Result<RegisterResponse>>
    {
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string? MobileNum { get; set; }
        public int RoleId { get; set; }
    }

    public class RegisterResponse
    {
        public string Email { get; set; } = null!;
        public bool RequiresVerification { get; set; }
    }

    public class VerifyEmailRequest : IRequest<Result<LoginResponse>>
    {
        public string Email { get; set; } = null!;
        public string Code { get; set; } = null!;
    }

    public class ResendOtpRequest : IRequest<Result>
    {
        public string Email { get; set; } = null!;
        public OtpPurpose Purpose { get; set; }
    }

    public class ForgotPasswordRequest : IRequest<Result>
    {
        public string Email { get; set; } = null!;
    }

    public class ResetPasswordRequest : IRequest<Result>
    {
        public string Email { get; set; } = null!;
        public string Code { get; set; } = null!;
        public string NewPassword { get; set; } = null!;
        public string ConfirmPassword { get; set; } = null!;
    }

    public class LoginRequest
    {
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;
        public string? IpAddress { get; set; }
        public string? UserAgent { get; set; }
    }

    public class LoginResponse
    {
        public string AccessToken { get; set; } = null!;
        public string RefreshToken { get; set; } = null!;
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string RoleName { get; set; } = null!;
        public List<string> Permissions { get; set; } = new();
    }

    public class RefreshTokenRequest
    {
        public string RefreshToken { get; set; } = null!;
    }

    public class UpdateProfileRequest
    {
        public string FullName { get; set; } = null!;
        public string? MobileNum { get; set; }
    }

    public class UserAccountResponse
    {
        public int UserId { get; set; }
        public string FullName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string? MobileNum { get; set; }
        public int? RoleId { get; set; }
        public string? RoleName { get; set; }
        public DateTime? CreatedAt { get; set; }
    }

}
