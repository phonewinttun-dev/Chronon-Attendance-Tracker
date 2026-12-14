using System.Security.Cryptography;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Shared;
using FluentEmail.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.Auth.Otp
{
    public sealed class OtpService
    {
        private const int MaxFailedAttempts = 5;
        private const int CooldownSeconds = 60;
        private const int MaxSendsPerHour = 5;
        private const int ExpiryMinutes = 10;

        private readonly AppDbContext _context;
        private readonly IFluentEmail _fluentEmail;
        private readonly ILogger<OtpService> _logger;

        public OtpService(AppDbContext context, IFluentEmail fluentEmail, ILogger<OtpService> logger)
        {
            _context = context;
            _fluentEmail = fluentEmail;
            _logger = logger;
        }

        public static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

        internal static Task<TblUser?> FindActiveUserByEmailAsync(
            AppDbContext context,
            string normalizedEmail,
            bool includeRole = false,
            CancellationToken cancellationToken = default)
        {
            IQueryable<TblUser> query = includeRole
                ? context.TblUsers.Include(u => u.Role)
                : context.TblUsers;

            return context.Database.IsRelational()
                ? query.FirstOrDefaultAsync(u => u.Email == normalizedEmail && u.DeleteFlag != true, cancellationToken)
                : query.FirstOrDefaultAsync(
                    u => u.Email != null && string.Equals(u.Email, normalizedEmail, StringComparison.OrdinalIgnoreCase) && u.DeleteFlag != true,
                    cancellationToken);
        }

        public async Task<Result> IssueAsync(TblUser user, OtpPurpose purpose, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var purposeValue = purpose.ToString();

            var latest = await _context.TblOtpcodes
                .AsNoTracking()
                .Where(o => o.UserId == user.UserId && o.Purpose == purposeValue && o.DeleteFlag != true)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (latest?.CreatedAt is { } lastCreated)
            {
                var elapsed = now - lastCreated;
                if (elapsed < TimeSpan.FromSeconds(CooldownSeconds))
                {
                    var remaining = Math.Max(1, (int)Math.Ceiling(CooldownSeconds - elapsed.TotalSeconds));
                    return Result.Failure($"Please wait {remaining} seconds before requesting another code.");
                }
            }

            var oneHourAgo = now.AddHours(-1);
            var recentCount = await _context.TblOtpcodes
                .CountAsync(o => o.UserId == user.UserId
                    && o.Purpose == purposeValue
                    && o.DeleteFlag != true
                    && o.CreatedAt >= oneHourAgo, ct);

            if (recentCount >= MaxSendsPerHour)
            {
                return Result.Failure("Too many codes requested. Try again later.");
            }

            var activeCodes = await _context.TblOtpcodes
                .Where(o => o.UserId == user.UserId
                    && o.Purpose == purposeValue
                    && o.DeleteFlag != true
                    && o.ConsumedAt == null
                    && o.ExpiresAt > now
                    && o.FailedAttempts < MaxFailedAttempts)
                .ToListAsync(ct);

            foreach (var active in activeCodes)
            {
                active.ConsumedAt = now;
                active.UpdatedAt = now;
            }

            var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
            var otpRow = new TblOtpcode
            {
                UserId = user.UserId,
                Purpose = purposeValue,
                CodeHash = BCrypt.Net.BCrypt.HashPassword(code),
                ExpiresAt = now.AddMinutes(ExpiryMinutes),
                FailedAttempts = 0,
                CreatedAt = now,
                UpdatedAt = now,
                DeleteFlag = false
            };

            _context.TblOtpcodes.Add(otpRow);
            await _context.SaveChangesAsync(ct);

            var subject = purpose == OtpPurpose.VerifyEmail
                ? "Verify your Chronon email"
                : "Reset your Chronon password";

            var actionText = purpose == OtpPurpose.VerifyEmail
                ? "verify your email address"
                : "reset your password";

            var body =
                $"Your Chronon verification code is: {code}\n\n" +
                $"Use this code to {actionText}. It is valid for {ExpiryMinutes} minutes.\n\n" +
                "If you did not request this, please ignore this email.";

            try
            {
                var sendResponse = await _fluentEmail
                    .To(user.Email)
                    .Subject(subject)
                    .Body(body, isHtml: false)
                    .SendAsync(ct);

                if (!sendResponse.Successful)
                {
                    _logger.LogWarning("Failed to send OTP email for purpose {Purpose}. Errors: {Errors}",
                        purposeValue, string.Join("; ", sendResponse.ErrorMessages));
                    _context.TblOtpcodes.Remove(otpRow);
                    await _context.SaveChangesAsync(ct);
                    return Result.Failure(AuthMessages.SendFailed);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exception while sending OTP email for purpose {Purpose}", purposeValue);
                _context.TblOtpcodes.Remove(otpRow);
                await _context.SaveChangesAsync(ct);
                return Result.Failure(AuthMessages.SendFailed);
            }

            return Result.Success("A new code has been sent.");
        }

        public async Task<Result> VerifyAsync(TblUser user, OtpPurpose purpose, string code, CancellationToken ct = default)
        {
            var now = DateTime.UtcNow;
            var purposeValue = purpose.ToString();

            var otp = await _context.TblOtpcodes
                .Where(o => o.UserId == user.UserId
                    && o.Purpose == purposeValue
                    && o.DeleteFlag != true
                    && o.ConsumedAt == null
                    && o.ExpiresAt > now
                    && o.FailedAttempts < MaxFailedAttempts)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (otp is null)
            {
                return Result.Failure(AuthMessages.CodeInvalid);
            }

            var trimmedCode = code?.Trim() ?? string.Empty;
            var isMatch = !string.IsNullOrEmpty(trimmedCode) && BCrypt.Net.BCrypt.Verify(trimmedCode, otp.CodeHash);

            if (!isMatch)
            {
                otp.FailedAttempts++;
                otp.UpdatedAt = now;
                await _context.SaveChangesAsync(ct);

                if (otp.FailedAttempts >= MaxFailedAttempts)
                {
                    return Result.Failure(AuthMessages.CodeInvalid);
                }

                var remaining = MaxFailedAttempts - otp.FailedAttempts;
                return Result.Failure($"Incorrect code. {remaining} attempt(s) left.");
            }

            otp.ConsumedAt = now;
            otp.UpdatedAt = now;
            await _context.SaveChangesAsync(ct);

            return Result.Success();
        }
    }
}
