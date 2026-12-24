using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.DTOs.Auth;
using ACST.Domain.Features.Auth.Otp;
using ACST.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace ACST.Domain.Features.Auth;

public sealed class AuthService : IAuthService
{
    private readonly AppDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly IConfiguration _configuration;

    public AuthService(AppDbContext context, ITokenService tokenService, IConfiguration configuration)
    {
        _context = context;
        _tokenService = tokenService;
        _configuration = configuration;
    }

    public async Task<Result<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var normalizedEmail = OtpService.NormalizeEmail(request.Email);

        var user = await OtpService.FindActiveUserByEmailAsync(_context, normalizedEmail, includeRole: true, cancellationToken);

        if (user == null || !VerifyPassword(request.Password, user.PasswordHash ?? ""))
        {
            return Result<LoginResponse>.Failure("Invalid email or password.");
        }

        if (!user.IsEmailVerified)
        {
            return Result<LoginResponse>.Failure(AuthMessages.EmailNotVerified);
        }

        return await CreateSessionAsync(user, cancellationToken);
    }

    public async Task<Result<LoginResponse>> CreateSessionAsync(TblUser user, CancellationToken cancellationToken = default)
    {
        // Retrieve Permissions for user role
        var permissions = await _context.TblRolepermissions
            .Where(rp => rp.RoleId == user.RoleId && rp.DeleteFlag != true && rp.Permission != null && rp.Permission.PermissionName != null)
            .Select(rp => rp.Permission!.PermissionName!)
            .ToListAsync(cancellationToken);

        var accessToken = _tokenService.GenerateAccessToken(user, permissions);
        var refreshTokenString = _tokenService.GenerateRefreshToken();
        var hashedRefreshToken = HashToken(refreshTokenString);

        // Store Hashed Refresh Token with 7-30 days stay logged in duration
        var userToken = new TblUsertoken
        {
            UserId = user.UserId,
            RefreshToken = hashedRefreshToken,
            IsRevoked = false,
            ExpiresAt = DateTime.UtcNow.AddDays(GetRefreshTokenExpiryInDays()),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            DeleteFlag = false
        };

        _context.TblUsertokens.Add(userToken);

        await _context.SaveChangesAsync(cancellationToken);

        var response = new LoginResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshTokenString,
            FullName = user.FullName ?? "",
            Email = user.Email ?? "",
            RoleName = user.Role?.RoleName ?? "",
            Permissions = permissions
        };

        return Result<LoginResponse>.Success(response, "Login successful.");
    }

    public async Task<Result<LoginResponse>> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken cancellationToken = default)
    {
        var hashedIncomingToken = HashToken(request.RefreshToken);

        var userToken = await _context.TblUsertokens
            .Include(ut => ut.User!)
            .ThenInclude(u => u.Role)
            .FirstOrDefaultAsync(ut => ut.RefreshToken == hashedIncomingToken && ut.DeleteFlag != true, cancellationToken);

        if (userToken == null || userToken.IsRevoked == true || userToken.ExpiresAt < DateTime.UtcNow || userToken.User == null || userToken.User.DeleteFlag == true)
        {
            return Result<LoginResponse>.Failure("Invalid or expired refresh token.");
        }

        // Generate new access and refresh token (Token Rotation)
        var user = userToken.User;

        var permissions = await _context.TblRolepermissions
            .Where(rp => rp.RoleId == user.RoleId && rp.DeleteFlag != true && rp.Permission != null && rp.Permission.PermissionName != null)
            .Select(rp => rp.Permission!.PermissionName!)
            .ToListAsync(cancellationToken);

        var newAccessToken = _tokenService.GenerateAccessToken(user, permissions);
        var newRefreshTokenString = _tokenService.GenerateRefreshToken();
        var newHashedRefreshToken = HashToken(newRefreshTokenString);

        // Revoke current refresh token
        userToken.IsRevoked = true;
        userToken.UpdatedAt = DateTime.UtcNow;

        // Add new hashed refresh token
        var newUsertoken = new TblUsertoken
        {
            UserId = user.UserId,
            RefreshToken = newHashedRefreshToken,
            IsRevoked = false,
            ExpiresAt = DateTime.UtcNow.AddDays(GetRefreshTokenExpiryInDays()),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            DeleteFlag = false
        };

        _context.TblUsertokens.Add(newUsertoken);
        await _context.SaveChangesAsync(cancellationToken);

        var response = new LoginResponse
        {
            AccessToken = newAccessToken,
            RefreshToken = newRefreshTokenString,
            FullName = user.FullName ?? "",
            Email = user.Email ?? "",
            RoleName = user.Role?.RoleName ?? "",
            Permissions = permissions
        };

        return Result<LoginResponse>.Success(response, "Tokens refreshed successfully.");
    }

    public async Task<Result> LogoutAsync(LogoutRequest request, CancellationToken cancellationToken = default)
    {
        var hashedToken = HashToken(request.RefreshToken);
        var userToken = await _context.TblUsertokens.FirstOrDefaultAsync(ut => ut.RefreshToken == hashedToken && ut.DeleteFlag != true, cancellationToken);
        if (userToken is not null)
        {
            userToken.IsRevoked = true;
            userToken.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync(cancellationToken);
        }

        // Same answer for unknown tokens, so the endpoint does not reveal which tokens exist.
        return Result.Success("Signed out.");
    }

    #region User Management
    public async Task<Result> UpdateProfileAsync(int userId, UpdateProfileRequest request, CancellationToken cancellationToken = default)
    {
        var user = await _context.TblUsers.FirstOrDefaultAsync(u => u.UserId == userId && u.DeleteFlag != true, cancellationToken);
        if (user == null)
        {
            return Result.Failure("User account not found.");
        }

        user.FullName = request.FullName;
        user.MobileNum = request.MobileNum;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return Result.Success("Profile updated successfully.");
    }

    public async Task<Result<List<UserAccountResponse>>> GetAllUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await _context.TblUsers
            .AsNoTracking()
            .Where(u => u.DeleteFlag != true)
            .Select(u => new UserAccountResponse
            {
                UserId = u.UserId,
                FullName = u.FullName ?? "",
                Email = u.Email ?? "",
                MobileNum = u.MobileNum,
                RoleId = u.RoleId,
                RoleName = u.Role != null ? u.Role.RoleName : "",
                CreatedAt = u.CreatedAt
            })
            .ToListAsync(cancellationToken);

        return Result<List<UserAccountResponse>>.Success(users);
    }

    public async Task<Result<UserAccountResponse>> DeleteUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.TblUsers.FirstOrDefaultAsync(u => u.UserId == userId && u.DeleteFlag != true, cancellationToken);
        if (user == null)
        {
            return Result<UserAccountResponse>.Failure("User account not found.");
        }
        user.DeleteFlag = true;
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return Result<UserAccountResponse>.Success(new UserAccountResponse
        {
            UserId = user.UserId,
            FullName = user.FullName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            MobileNum = user.MobileNum,
            RoleId = user.RoleId,
            RoleName = user.Role?.RoleName,
            CreatedAt = user.CreatedAt
        });
    }
    #endregion

    #region Helper Functions
    private string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    private bool VerifyPassword(string password, string passwordHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(passwordHash))
            return false;

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, passwordHash);
        }
        catch
        {
            return false;
        }
    }

    private static string HashToken(string token)
    {
        var hashedBytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToBase64String(hashedBytes);
    }

    private double GetRefreshTokenExpiryInDays()
    {
        if (double.TryParse(_configuration["JwtSettings:RefreshTokenExpiryInDays"], out double days))
        {
            return Math.Clamp(days, 7, 30);
        }
        return 30; // Default 30 days stay logged in duration
    }
    #endregion
}
