using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.Auth.Otp
{
    public sealed class VerifyEmailHandler : IRequestHandler<VerifyEmailRequest, Result<LoginResponse>>
    {
        private readonly AppDbContext _context;
        private readonly OtpService _otpService;
        private readonly IAuthService _authService;

        public VerifyEmailHandler(AppDbContext context, OtpService otpService, IAuthService authService)
        {
            _context = context;
            _otpService = otpService;
            _authService = authService;
        }

        public async ValueTask<Result<LoginResponse>> Handle(VerifyEmailRequest request, CancellationToken cancellationToken)
        {
            var normalizedEmail = OtpService.NormalizeEmail(request.Email);

            var user = await OtpService.FindActiveUserByEmailAsync(_context, normalizedEmail, includeRole: true, cancellationToken);

            if (user is null || user.IsEmailVerified)
            {
                return Result<LoginResponse>.Failure(AuthMessages.CodeInvalid);
            }

            var verifyResult = await _otpService.VerifyAsync(user, OtpPurpose.VerifyEmail, request.Code, cancellationToken);
            if (verifyResult.IsFailure)
            {
                return Result<LoginResponse>.Failure(verifyResult.Message);
            }

            user.IsEmailVerified = true;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);

            return await _authService.CreateSessionAsync(user, cancellationToken);
        }
    }
}
