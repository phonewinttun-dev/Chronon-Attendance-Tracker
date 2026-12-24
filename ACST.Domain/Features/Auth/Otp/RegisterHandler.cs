using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.Auth.Otp;

public sealed class RegisterHandler : IRequestHandler<RegisterRequest, Result<RegisterResponse>>
{
    private readonly AppDbContext _context;
    private readonly OtpService _otpService;

    public RegisterHandler(AppDbContext context, OtpService otpService)
    {
        _context = context;
        _otpService = otpService;
    }

    public async ValueTask<Result<RegisterResponse>> Handle(RegisterRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 6)
        {
            return Result<RegisterResponse>.Failure("Password must be at least 6 characters.");
        }

        if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
        {
            return Result<RegisterResponse>.Failure("Passwords do not match.");
        }

        var normalizedEmail = OtpService.NormalizeEmail(request.Email);
        var now = DateTime.UtcNow;

        var existingUser = await OtpService.FindActiveUserByEmailAsync(_context, normalizedEmail, cancellationToken: cancellationToken);

        if (existingUser is not null)
        {
            if (existingUser.IsEmailVerified)
            {
                return Result<RegisterResponse>.Failure("Email is already registered.");
            }

            // Send the code first, so a blocked or failed request leaves the pending account unchanged.
            var reissueResult = await _otpService.IssueAsync(existingUser, OtpPurpose.VerifyEmail, cancellationToken);
            if (reissueResult.IsFailure)
            {
                return Result<RegisterResponse>.Failure(reissueResult.Message);
            }

            // Sending takes time. Never replace the password if the owner verified the account meanwhile.
            await _context.Entry(existingUser).ReloadAsync(cancellationToken);
            if (existingUser.IsEmailVerified)
            {
                return Result<RegisterResponse>.Failure("Email is already registered.");
            }

            existingUser.FullName = request.FullName;
            existingUser.MobileNum = request.MobileNum;
            existingUser.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
            existingUser.UpdatedAt = now;
            await _context.SaveChangesAsync(cancellationToken);
        }
        else
        {
            var role = await _context.TblRoles.FirstOrDefaultAsync(r => r.RoleName == "User" && r.DeleteFlag != true, cancellationToken)
                   ?? await _context.TblRoles.FirstOrDefaultAsync(r => r.DeleteFlag != true, cancellationToken);

            if (role is null)
            {
                return Result<RegisterResponse>.Failure("Default role 'User' could not be found.");
            }

            var user = new TblUser
            {
                Email = normalizedEmail,
                FullName = request.FullName,
                MobileNum = request.MobileNum,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                RoleId = role.RoleId,
                IsEmailVerified = false,
                CreatedAt = now,
                UpdatedAt = now,
                DeleteFlag = false
            };

            _context.TblUsers.Add(user);
            await _context.SaveChangesAsync(cancellationToken);

            var issueResult = await _otpService.IssueAsync(user, OtpPurpose.VerifyEmail, cancellationToken);
            if (issueResult.IsFailure)
            {
                return Result<RegisterResponse>.Failure(issueResult.Message);
            }
        }

        return Result<RegisterResponse>.Success(
            new RegisterResponse
            {
                Email = normalizedEmail,
                RequiresVerification = true
            },
            "Verification code sent to your email.");
    }
}
