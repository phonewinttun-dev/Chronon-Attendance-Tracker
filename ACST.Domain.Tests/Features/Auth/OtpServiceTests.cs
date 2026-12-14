using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth.Otp;
using FluentEmail.Core;
using FluentEmail.Core.Interfaces;
using FluentEmail.Core.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class OtpServiceTests
{
    private readonly AppDbContext _context;
    private readonly FakeEmailSender _sender;
    private readonly OtpService _service;

    public OtpServiceTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _sender = new FakeEmailSender();
        var fluentEmail = new Email(new FluentEmail.Core.Defaults.ReplaceRenderer(), _sender, "no-reply@chronon.local", "Chronon");
        _service = new OtpService(_context, fluentEmail, NullLogger<OtpService>.Instance);
    }

    private async Task<TblUser> SeedUserAsync(string email = "user@example.com")
    {
        var user = new TblUser
        {
            Email = email,
            FullName = "Test User",
            IsEmailVerified = false,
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
        Assert.True(match.Success, $"Expected 6-digit code in body: {body}");
        return match.Value;
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task IssueAndVerify_ValidCode_SucceedsAndStoresHashedCode()
    {
        var user = await SeedUserAsync();

        var issueResult = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);

        Assert.True(issueResult.IsSuccess);
        Assert.Single(_sender.SentEmails);
        var plainCode = ExtractCode(_sender.SentEmails[0].Body);

        var row = await _context.TblOtpcodes.SingleAsync();
        Assert.NotEqual(plainCode, row.CodeHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(plainCode, row.CodeHash));

        var verifyResult = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, plainCode);
        Assert.True(verifyResult.IsSuccess);

        var consumed = await _context.TblOtpcodes.SingleAsync();
        Assert.NotNull(consumed.ConsumedAt);

        // Single-use: second verification fails
        var reuseResult = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, plainCode);
        Assert.False(reuseResult.IsSuccess);
        Assert.Equal(AuthMessages.CodeInvalid, reuseResult.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Verify_WrongCode_DecrementsAttemptsAndInvalidatesOnFifthFailure()
    {
        var user = await SeedUserAsync();
        await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        var plainCode = ExtractCode(_sender.SentEmails[0].Body);
        var wrongCode = plainCode == "000000" ? "111111" : "000000";

        for (var i = 1; i <= 4; i++)
        {
            var res = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, wrongCode);
            Assert.False(res.IsSuccess);
            Assert.Equal($"Incorrect code. {5 - i} attempt(s) left.", res.Message);
        }

        var fifth = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, wrongCode);
        Assert.False(fifth.IsSuccess);
        Assert.Equal(AuthMessages.CodeInvalid, fifth.Message);

        // Even the correct code is now rejected
        var afterExhausted = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, plainCode);
        Assert.False(afterExhausted.IsSuccess);
        Assert.Equal(AuthMessages.CodeInvalid, afterExhausted.Message);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task Issue_NewCode_SupersedesPreviousActiveCode()
    {
        var user = await SeedUserAsync();
        await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        var firstCode = ExtractCode(_sender.SentEmails[0].Body);

        // Backdate first code beyond cooldown
        var firstRow = await _context.TblOtpcodes.SingleAsync();
        firstRow.CreatedAt = DateTime.UtcNow.AddSeconds(-65);
        await _context.SaveChangesAsync();

        var secondIssue = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        Assert.True(secondIssue.IsSuccess);
        var secondCode = ExtractCode(_sender.SentEmails[1].Body);

        var oldVerify = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, firstCode);
        Assert.False(oldVerify.IsSuccess);

        var newVerify = await _service.VerifyAsync(user, OtpPurpose.VerifyEmail, secondCode);
        Assert.True(newVerify.IsSuccess);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Issue_WithinCooldown_RefusesResend()
    {
        var user = await SeedUserAsync();
        var first = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        Assert.True(first.IsSuccess);

        var second = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        Assert.False(second.IsSuccess);
        Assert.Contains("Please wait", second.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Issue_SixthSendWithinHour_Refused()
    {
        var user = await SeedUserAsync();
        for (var i = 0; i < 5; i++)
        {
            _context.TblOtpcodes.Add(new TblOtpcode
            {
                UserId = user.UserId,
                Purpose = OtpPurpose.VerifyEmail.ToString(),
                CodeHash = "hash",
                ExpiresAt = DateTime.UtcNow.AddMinutes(10),
                CreatedAt = DateTime.UtcNow.AddMinutes(-(i + 2)),
                UpdatedAt = DateTime.UtcNow.AddMinutes(-(i + 2)),
                DeleteFlag = false
            });
        }
        await _context.SaveChangesAsync();

        var sixth = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        Assert.False(sixth.IsSuccess);
        Assert.Equal("Too many codes requested. Try again later.", sixth.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task Verify_PurposeMismatch_Rejected()
    {
        var user = await SeedUserAsync();
        await _service.IssueAsync(user, OtpPurpose.VerifyEmail);
        var code = ExtractCode(_sender.SentEmails[0].Body);

        var res = await _service.VerifyAsync(user, OtpPurpose.ResetPassword, code);
        Assert.False(res.IsSuccess);
        Assert.Equal(AuthMessages.CodeInvalid, res.Message);
    }

    [Fact]
    [Trait("Category", "negative")]
    public async Task Issue_SendFailure_RemovesRowAndReturnsSendFailed()
    {
        var user = await SeedUserAsync();
        _sender.ShouldFail = true;

        var res = await _service.IssueAsync(user, OtpPurpose.VerifyEmail);

        Assert.False(res.IsSuccess);
        Assert.Equal(AuthMessages.SendFailed, res.Message);
        Assert.Empty(await _context.TblOtpcodes.ToListAsync());
    }
}

internal sealed class FakeEmailSender : ISender
{
    public List<SentEmailRecord> SentEmails { get; } = [];
    public bool ShouldFail { get; set; }

    public SendResponse Send(IFluentEmail email, CancellationToken? token = null)
        => SendAsync(email, token).GetAwaiter().GetResult();

    public Task<SendResponse> SendAsync(IFluentEmail email, CancellationToken? token = null)
    {
        if (ShouldFail)
        {
            return Task.FromResult(new SendResponse { ErrorMessages = ["Simulated SMTP failure"] });
        }

        var to = email.Data.ToAddresses.FirstOrDefault()?.EmailAddress ?? string.Empty;
        SentEmails.Add(new SentEmailRecord(to, email.Data.Subject ?? string.Empty, email.Data.Body ?? string.Empty));
        return Task.FromResult(new SendResponse());
    }
}

internal sealed record SentEmailRecord(string To, string Subject, string Body);
