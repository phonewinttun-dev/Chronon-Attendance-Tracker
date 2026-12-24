using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth;
using ACST.Domain.Features.Auth.Otp;
using FluentEmail.Core;
using FluentEmail.Core.Defaults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class RegisterAndVerifyHandlerTests
{
    private readonly AppDbContext _context;
    private readonly FakeEmailSender _sender;
    private readonly OtpService _otpService;
    private readonly AuthService _authService;
    private readonly RegisterHandler _registerHandler;
    private readonly VerifyEmailHandler _verifyHandler;

    public RegisterAndVerifyHandlerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _sender = new FakeEmailSender();
        var fluentEmail = new Email(new ReplaceRenderer(), _sender, "no-reply@chronon.local", "Chronon");
        _otpService = new OtpService(_context, fluentEmail, NullLogger<OtpService>.Instance);
        _authService = new AuthService(_context, new DummyTokenService(), new ConfigurationBuilder().Build());
        _registerHandler = new RegisterHandler(_context, _otpService);
        _verifyHandler = new VerifyEmailHandler(_context, _otpService, _authService);
    }

    private async Task SeedUserRoleAsync()
    {
        _context.TblRoles.Add(new TblRole { RoleId = 1, RoleName = "User", DeleteFlag = false });
        await _context.SaveChangesAsync();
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
    public async Task Register_NewEmail_CreatesUnverifiedUserAndSendsOneCode()
    {
        await SeedUserRoleAsync();

        var result = await _registerHandler.Handle(new RegisterRequest
        {
            Email = "  NewUser@Example.com ",
            FullName = "New User",
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            MobileNum = "+95911122233"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Data);
        Assert.Equal("newuser@example.com", result.Data.Email);
        Assert.True(result.Data.RequiresVerification);

        var user = await _context.TblUsers.SingleAsync();
        Assert.False(user.IsEmailVerified);
        Assert.Equal("newuser@example.com", user.Email);
        Assert.Single(_sender.SentEmails);
        Assert.Single(await _context.TblOtpcodes.ToListAsync());
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task Register_ExistingUnverifiedEmail_UpdatesDetailsAndSendsFreshCode()
    {
        await SeedUserRoleAsync();
        _context.TblUsers.Add(new TblUser
        {
            Email = "pending@example.com",
            FullName = "Old Name",
            PasswordHash = BCrypt.Net.BCrypt.HashPassword("OldPass123"),
            RoleId = 1,
            IsEmailVerified = false,
            DeleteFlag = false
        });
        await _context.SaveChangesAsync();

        var result = await _registerHandler.Handle(new RegisterRequest
        {
            Email = "PENDING@example.com",
            FullName = "Updated Name",
            Password = "NewPassword123!",
            ConfirmPassword = "NewPassword123!",
            MobileNum = "+95999999999"
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var user = await _context.TblUsers.SingleAsync();
        Assert.Equal("Updated Name", user.FullName);
        Assert.Equal("+95999999999", user.MobileNum);
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPassword123!", user.PasswordHash));
        Assert.False(user.IsEmailVerified);
        Assert.Single(_sender.SentEmails);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Register_VerifiedEmail_Rejected()
    {
        await SeedUserRoleAsync();
        _context.TblUsers.Add(new TblUser
        {
            Email = "verified@example.com",
            FullName = "Verified",
            RoleId = 1,
            IsEmailVerified = true,
            DeleteFlag = false
        });
        await _context.SaveChangesAsync();

        var result = await _registerHandler.Handle(new RegisterRequest
        {
            Email = "verified@example.com",
            FullName = "Intruder",
            Password = "Password123!",
            ConfirmPassword = "Password123!"
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Email is already registered.", result.Message);
        Assert.Empty(_sender.SentEmails);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task VerifyEmail_CorrectCode_MarksVerifiedAndReturnsTokens()
    {
        await SeedUserRoleAsync();
        await _registerHandler.Handle(new RegisterRequest
        {
            Email = "verifyme@example.com",
            FullName = "Verify Me",
            Password = "Password123!",
            ConfirmPassword = "Password123!"
        }, CancellationToken.None);

        var code = ExtractCode(_sender.SentEmails[0].Body);

        var verifyResult = await _verifyHandler.Handle(new VerifyEmailRequest
        {
            Email = "VERIFYME@example.com",
            Password = "Password123!",
            Code = code
        }, CancellationToken.None);

        Assert.True(verifyResult.IsSuccess);
        Assert.NotNull(verifyResult.Data);
        Assert.Equal("mock.access.token", verifyResult.Data.AccessToken);
        Assert.Equal("mock.refresh.token", verifyResult.Data.RefreshToken);

        var user = await _context.TblUsers.SingleAsync();
        Assert.True(user.IsEmailVerified);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Register_ShortPassword_Rejected()
    {
        // Arrange
        await SeedUserRoleAsync();
        var request = new RegisterRequest
        {
            Email = "short@example.com",
            FullName = "Short Pass",
            Password = "12345",
            ConfirmPassword = "12345"
        };

        // Act
        var result = await _registerHandler.Handle(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Password must be at least 6 characters.", result.Message);
        Assert.Empty(await _context.TblUsers.ToListAsync());
        Assert.Empty(_sender.SentEmails);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Register_MismatchedConfirmPassword_Rejected()
    {
        // Arrange
        await SeedUserRoleAsync();
        var request = new RegisterRequest
        {
            Email = "mismatch@example.com",
            FullName = "Mismatch User",
            Password = "Password123!",
            ConfirmPassword = "DifferentPassword123!"
        };

        // Act
        var result = await _registerHandler.Handle(request, CancellationToken.None);

        // Assert
        Assert.False(result.IsSuccess);
        Assert.Equal("Passwords do not match.", result.Message);
        Assert.Empty(await _context.TblUsers.ToListAsync());
        Assert.Empty(_sender.SentEmails);
    }

    private static RegisterRequest SignUp(string password) => new()
    {
        Email = "victim@example.com",
        FullName = "Victim",
        Password = password,
        ConfirmPassword = password
    };

    private static VerifyEmailRequest Verify(string password, string code) => new()
    {
        Email = "victim@example.com",
        Password = password,
        Code = code
    };

    private async Task EndCooldownAsync()
    {
        foreach (var otp in await _context.TblOtpcodes.ToListAsync())
        {
            otp.CreatedAt = otp.CreatedAt!.Value.AddMinutes(-2);
        }

        await _context.SaveChangesAsync();
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task VerifyEmail_AfterAttackerSignsUpAgain_RejectsOwnerAndStaysUnverified()
    {
        // Arrange
        await SeedUserRoleAsync();
        await _registerHandler.Handle(SignUp("OwnerPass123!"), CancellationToken.None);
        await EndCooldownAsync();
        var attack = await _registerHandler.Handle(SignUp("AttackerPass123!"), CancellationToken.None);
        Assert.True(attack.IsSuccess, attack.Message);

        // Act
        var result = await _verifyHandler.Handle(Verify("OwnerPass123!", ExtractCode(_sender.SentEmails[1].Body)), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(AuthMessages.VerificationInvalid, result.Message);
        Assert.False((await _context.TblUsers.SingleAsync()).IsEmailVerified);
    }

    [Fact]
    [Trait("Category", "positive")]
    public async Task VerifyEmail_WrongPassword_DoesNotUseUpTheCode()
    {
        // Arrange
        await SeedUserRoleAsync();
        await _registerHandler.Handle(SignUp("OwnerPass123!"), CancellationToken.None);
        var code = ExtractCode(_sender.SentEmails[0].Body);

        // Act
        var wrong = await _verifyHandler.Handle(Verify("Typo123!", code), CancellationToken.None);
        var right = await _verifyHandler.Handle(Verify("OwnerPass123!", code), CancellationToken.None);

        // Assert
        Assert.True(wrong.IsFailure);
        Assert.True(right.IsSuccess, right.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Register_AgainDuringCooldown_LeavesPasswordUnchanged()
    {
        // Arrange
        await SeedUserRoleAsync();
        await _registerHandler.Handle(SignUp("OwnerPass123!"), CancellationToken.None);

        // Act
        var result = await _registerHandler.Handle(SignUp("AttackerPass123!"), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        var user = await _context.TblUsers.AsNoTracking().SingleAsync();
        Assert.True(BCrypt.Net.BCrypt.Verify("OwnerPass123!", user.PasswordHash));
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Register_OnlyAdminRoleExists_CreatesNoUser()
    {
        // Arrange
        _context.TblRoles.Add(new TblRole { RoleId = 1, RoleName = "Admin", DeleteFlag = false });
        await _context.SaveChangesAsync();

        // Act
        var result = await _registerHandler.Handle(SignUp("OwnerPass123!"), CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Empty(await _context.TblUsers.ToListAsync());
    }

    private sealed class DummyTokenService : ITokenService
    {
        public string GenerateAccessToken(TblUser user, IEnumerable<string>? permissions = null) => "mock.access.token";
        public string GenerateRefreshToken() => "mock.refresh.token";
        public ClaimsPrincipal GetPrincipalFromExpiredToken(string token) => new();
    }
}
