using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.Auth.Otp
{
    public class ForgotPasswordHandler : IRequestHandler<ForgotPasswordRequest, Result>
    {
        private readonly AppDbContext _context;
        private readonly OtpService _otpService;
        private readonly ILogger<ForgotPasswordHandler> _logger;

        public ForgotPasswordHandler(AppDbContext context, OtpService otpService, ILogger<ForgotPasswordHandler> logger)
        {
            _context = context;
            _otpService = otpService;
            _logger = logger;
        }

        public async ValueTask<Result> Handle(ForgotPasswordRequest request, CancellationToken cancellationToken)
        {
            var normalizedEmail = OtpService.NormalizeEmail(request.Email);

            var user = await _context.TblUsers
                .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == normalizedEmail && u.DeleteFlag != true, cancellationToken);

            if (user is not null && user.IsEmailVerified)
            {
                var issueResult = await _otpService.IssueAsync(user, OtpPurpose.ResetPassword, cancellationToken);
                if (issueResult.IsFailure)
                {
                    _logger.LogWarning("Forgot password OTP issue skipped/failed for user {UserId}: {Reason}",
                        user.UserId, issueResult.Message);
                }
            }

            return Result.Success(AuthMessages.ForgotPasswordSent);
        }
    }
}
