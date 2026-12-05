using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth.Otp;
using FluentEmail.Core;
using FluentEmail.Core.Defaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class PasswordResetHandlerTests
{
    private readonly AppDbContext _context;
    private readonly FakeEmailSender _sender;
    private readonly OtpService _otpService;
    private readonly ForgotPasswordHandler _forgotHandler;
    private readonly ResetPasswordHandler _resetHandler;

    public PasswordResetHandlerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _sender = new FakeEmailSender();
        var fluentEmail = new Email(new ReplaceRenderer(), _sender, "no-reply@chronon.local", "Chronon");
        _otpService = new OtpService(_context, fluentEmail, NullLogger<OtpService>.Instance);
        _forgotHandler = new ForgotPasswordHandler(_context, _otpService, NullLogger<ForgotPasswordHandler>.Instance);
        _resetHandler = new ResetPasswordHandler(_context, _otpService);
    }

    private async Task<TblUser> SeedVerifiedUserAsync(string email = "verified@example.com")
    {
        var user = new TblUser
        {
            Email = email,
            FullName = "Verified User",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("OldPassword123!"),
            IsEmailVerified = true,
            DeleteFlag = false,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _context.TblUsers.Add(user);
        await _context.SaveChangesAsync();
        return user;
    }

    private static string ExtractCode(string body)
    {
        var match = Regex.Match(body, @"\b\d{6}\b");
        Assert.True(match.Success);
        return match.Value;
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task ForgotPassword_ExistingAndUnknownEmails_ReturnIdenticalResponseAndOnlyExistingGetsCode()
    {
        await SeedVerifiedUserAsync("known@example.com");

        var knownResult = await _forgotHandler.Handle(new ForgotPasswordRequest { Email = "KNOWN@example.com" }, CancellationToken.None);
        var unknownResult = await _forgotHandler.Handle(new ForgotPasswordRequest { Email = "nobody@example.com" }, CancellationToken.None);

        Assert.True(knownResult.IsSuccess);
        Assert.True(unknownResult.IsSuccess);
        Assert.Equal(AuthMessages.ForgotPasswordSent, knownResult.Message);
        Assert.Equal(knownResult.Message, unknownResult.Message);

        Assert.Single(_sender.SentEmails);
        Assert.Equal("known@example.com", _sender.SentEmails[0].To);
        Assert.Single(await _context.TblOtpcodes.ToListAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task ForgotPassword_UnverifiedAccount_DoesNotSendCodeButReturnsNeutralMessage()
    {
        _context.TblUsers.Add(new TblUser
        {
            Email = "unverified@example.com",
            FullName = "Unverified",
            IsEmailVerified = false,
            DeleteFlag = false
        });
        await _context.SaveChangesAsync();

        var result = await _forgotHandler.Handle(new ForgotPasswordRequest { Email = "unverified@example.com" }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AuthMessages.ForgotPasswordSent, result.Message);
        Assert.Empty(_sender.SentEmails);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task ResetPassword_ValidCode_UpdatesPasswordAndRevokesAllTokens()
    {
        var user = await SeedVerifiedUserAsync("reset@example.com");
        _context.TblUsertokens.AddRange(
            new TblUsertoken { UserId = user.UserId, RefreshToken = "token-1", IsRevoked = false, DeleteFlag = false },
            new TblUsertoken { UserId = user.UserId, RefreshToken = "token-2", IsRevoked = false, DeleteFlag = false }
        );
        await _context.SaveChangesAsync();

        await _forgotHandler.Handle(new ForgotPasswordRequest { Email = "reset@example.com" }, CancellationToken.None);
        var code = ExtractCode(_sender.SentEmails[0].Body);

        var resetResult = await _resetHandler.Handle(new ResetPasswordRequest
        {
            Email = "reset@example.com",
            Code = code,
            NewPassword = "NewStrongPassword123!",
            ConfirmPassword = "NewStrongPassword123!"
        }, CancellationToken.None);

        Assert.True(resetResult.IsSuccess);
        Assert.Equal("Your password has been reset. Please sign in.", resetResult.Message);

        var updatedUser = await _context.TblUsers.SingleAsync(u => u.UserId == user.UserId);
        Assert.True(BCrypt.Net.BCrypt.Verify("NewStrongPassword123!", updatedUser.PasswordHash));
        Assert.False(BCrypt.Net.BCrypt.Verify("OldPassword123!", updatedUser.PasswordHash));

        var tokens = await _context.TblUsertokens.Where(t => t.UserId == user.UserId).ToListAsync();
        Assert.All(tokens, t => Assert.True(t.IsRevoked));
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task ResetPassword_VerifyEmailPurposeCode_Rejected()
    {
        var user = await SeedVerifiedUserAsync("purpose@example.com");
        await _otpService.IssueAsync(user, OtpPurpose.VerifyEmail);
        var verifyCode = ExtractCode(_sender.SentEmails[0].Body);

        var result = await _resetHandler.Handle(new ResetPasswordRequest
        {
            Email = "purpose@example.com",
            Code = verifyCode,
            NewPassword = "NewStrongPassword123!",
            ConfirmPassword = "NewStrongPassword123!"
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(AuthMessages.CodeInvalid, result.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task ResetPassword_MismatchedConfirmPassword_Rejected()
    {
        var result = await _resetHandler.Handle(new ResetPasswordRequest
        {
            Email = "reset@example.com",
            Code = "123456",
            NewPassword = "NewStrongPassword123!",
            ConfirmPassword = "DifferentPassword123!"
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Passwords do not match.", result.Message);
    }
}
