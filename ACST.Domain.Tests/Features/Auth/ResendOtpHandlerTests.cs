using System;
using System.Threading;
using System.Threading.Tasks;
using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth.Otp;
using ACST.Shared;
using FluentEmail.Core;
using FluentEmail.Core.Defaults;
using Mediator;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ACST.Domain.Tests.Features.Auth;

public class ResendOtpHandlerTests
{
    private readonly AppDbContext _context;
    private readonly FakeEmailSender _sender;
    private readonly OtpService _otpService;
    private readonly StubMediatorSender _mediatorSender;
    private readonly ResendOtpHandler _handler;

    public ResendOtpHandlerTests()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(databaseName: Guid.NewGuid().ToString())
            .Options;

        _context = new AppDbContext(options);
        _sender = new FakeEmailSender();
        var fluentEmail = new Email(new ReplaceRenderer(), _sender, "no-reply@chronon.local", "Chronon");
        _otpService = new OtpService(_context, fluentEmail, NullLogger<OtpService>.Instance);
        var forgotHandler = new ForgotPasswordHandler(_context, _otpService, NullLogger<ForgotPasswordHandler>.Instance);
        _mediatorSender = new StubMediatorSender(forgotHandler);
        _handler = new ResendOtpHandler(_context, _otpService, _mediatorSender);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task ResendOtp_UnknownOrVerifiedEmail_ReturnsSuccessWithoutSendingCode()
    {
        _context.TblUsers.Add(new TblUser
        {
            Email = "verified@example.com",
            FullName = "Verified",
            IsEmailVerified = true,
            DeleteFlag = false
        });
        await _context.SaveChangesAsync();

        var unknownResult = await _handler.Handle(new ResendOtpRequest
        {
            Email = "ghost@example.com",
            Purpose = OtpPurpose.VerifyEmail
        }, CancellationToken.None);

        var verifiedResult = await _handler.Handle(new ResendOtpRequest
        {
            Email = "verified@example.com",
            Purpose = OtpPurpose.VerifyEmail
        }, CancellationToken.None);

        Assert.True(unknownResult.IsSuccess);
        Assert.True(verifiedResult.IsSuccess);
        Assert.Equal("A new code has been sent.", unknownResult.Message);
        Assert.Equal("A new code has been sent.", verifiedResult.Message);
        Assert.Empty(_sender.SentEmails);
        Assert.Empty(await _context.TblOtpcodes.ToListAsync());
    }

    [Fact]
    [Trait("Category", "negative")]
    [Trait("Category", "security")]
    public async Task ResendOtp_VerifyEmail_SixthSendWithinHourRefused()
    {
        var user = new TblUser
        {
            Email = "unverified@example.com",
            FullName = "Unverified",
            IsEmailVerified = false,
            DeleteFlag = false
        };
        _context.TblUsers.Add(user);
        await _context.SaveChangesAsync();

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

        var result = await _handler.Handle(new ResendOtpRequest
        {
            Email = "unverified@example.com",
            Purpose = OtpPurpose.VerifyEmail
        }, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Too many codes requested. Try again later.", result.Message);
        Assert.Empty(_sender.SentEmails);
    }

    [Fact]
    [Trait("Category", "positive")]
    [Trait("Category", "security")]
    public async Task ResendOtp_ResetPassword_DelegatesToForgotPasswordHandler()
    {
        _context.TblUsers.Add(new TblUser
        {
            Email = "user@example.com",
            FullName = "User",
            IsEmailVerified = true,
            DeleteFlag = false
        });
        await _context.SaveChangesAsync();

        var result = await _handler.Handle(new ResendOtpRequest
        {
            Email = "user@example.com",
            Purpose = OtpPurpose.ResetPassword
        }, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(AuthMessages.ForgotPasswordSent, result.Message);
        Assert.Single(_sender.SentEmails);
    }

    private sealed class StubMediatorSender(ForgotPasswordHandler forgotHandler) : ISender
    {
        public async ValueTask<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
        {
            if (request is ForgotPasswordRequest forgot)
            {
                var res = await forgotHandler.Handle(forgot, cancellationToken);
                return (TResponse)(object)res;
            }
            throw new NotSupportedException();
        }

        public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamQuery<TResponse> query, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<TResponse> CreateStream<TResponse>(IStreamCommand<TResponse> command, CancellationToken cancellationToken = default) => throw new NotSupportedException();
        public IAsyncEnumerable<object?> CreateStream(object message, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
