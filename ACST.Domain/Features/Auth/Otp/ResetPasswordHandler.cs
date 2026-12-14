using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.Auth.Otp
{
    public class ResetPasswordHandler : IRequestHandler<ResetPasswordRequest, Result>
    {
        private readonly AppDbContext _context;
        private readonly OtpService _otpService;

        public ResetPasswordHandler(AppDbContext context, OtpService otpService)
        {
            _context = context;
            _otpService = otpService;
        }

        public async ValueTask<Result> Handle(ResetPasswordRequest request, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            {
                return Result.Failure("Password must be at least 6 characters.");
            }

            if (!string.Equals(request.NewPassword, request.ConfirmPassword, StringComparison.Ordinal))
            {
                return Result.Failure("Passwords do not match.");
            }

            var normalizedEmail = OtpService.NormalizeEmail(request.Email);

            var user = await _context.TblUsers
                .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == normalizedEmail && u.DeleteFlag != true, cancellationToken);

            if (user is null || !user.IsEmailVerified)
            {
                return Result.Failure(AuthMessages.CodeInvalid);
            }

            var verifyResult = await _otpService.VerifyAsync(user, OtpPurpose.ResetPassword, request.Code, cancellationToken);
            if (verifyResult.IsFailure)
            {
                return verifyResult;
            }

            var now = DateTime.UtcNow;
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            user.UpdatedAt = now;

            if (_context.Database.IsRelational())
            {
                await _context.SaveChangesAsync(cancellationToken);
                await _context.TblUsertokens
                    .Where(t => t.UserId == user.UserId && t.IsRevoked != true)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(t => t.IsRevoked, true)
                        .SetProperty(t => t.UpdatedAt, now), cancellationToken);
            }
            else
            {
                var activeTokens = await _context.TblUsertokens
                    .Where(t => t.UserId == user.UserId && t.IsRevoked != true)
                    .ToListAsync(cancellationToken);

                foreach (var token in activeTokens)
                {
                    token.IsRevoked = true;
                    token.UpdatedAt = now;
                }

                await _context.SaveChangesAsync(cancellationToken);
            }

            return Result.Success("Your password has been reset. Please sign in.");
        }
    }
}
