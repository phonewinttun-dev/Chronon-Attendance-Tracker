using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using Mediator;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.Auth.Otp
{
    public class ResendOtpHandler : IRequestHandler<ResendOtpRequest, Result>
    {
        private readonly AppDbContext _context;
        private readonly OtpService _otpService;
        private readonly ISender _sender;

        public ResendOtpHandler(AppDbContext context, OtpService otpService, ISender sender)
        {
            _context = context;
            _otpService = otpService;
            _sender = sender;
        }

        public async ValueTask<Result> Handle(ResendOtpRequest request, CancellationToken cancellationToken)
        {
            if (request.Purpose == OtpPurpose.ResetPassword)
            {
                return await _sender.Send(new ForgotPasswordRequest { Email = request.Email }, cancellationToken);
            }

            var normalizedEmail = OtpService.NormalizeEmail(request.Email);
            var user = await _context.TblUsers
                .FirstOrDefaultAsync(u => u.Email != null && u.Email.ToLower() == normalizedEmail && u.DeleteFlag != true, cancellationToken);

            if (user is null || user.IsEmailVerified)
            {
                return Result.Success("A new code has been sent.");
            }

            return await _otpService.IssueAsync(user, OtpPurpose.VerifyEmail, cancellationToken);
        }
    }
}
