using System.Text.RegularExpressions;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Models.Entities;
using HRKnowledgeBase.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Services.Authentication;

public sealed class AuthService
{
    private readonly ApplicationDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly JwtTokenService _jwtTokenService;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        ApplicationDbContext db,
        IPasswordHasher<User> passwordHasher,
        JwtTokenService jwtTokenService,
        ILogger<AuthService> logger)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
        _logger = logger;
    }

    public async Task<AuthResponse> RegisterCompanyAsync(
        RegisterCompanyRequest request,
        CancellationToken cancellationToken)
    {
        string normalizedEmail = request.AdminEmail.Trim().ToLowerInvariant();
        bool emailExists = await _db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (emailExists)
            throw new ArgumentException("An account with this email already exists.");

        string baseSlug = GenerateSlug(request.CompanyName);
        string slug = baseSlug;
        int suffix = 1;
        while (await _db.Companies.AnyAsync(c => c.Slug == slug, cancellationToken))
        {
            slug = $"{baseSlug}-{suffix++}";
        }

        var company = new Company
        {
            Name = request.CompanyName.Trim(),
            Slug = slug,
            IsActive = true
        };

        var admin = new User
        {
            CompanyId = company.Id,
            Company = company,
            Email = normalizedEmail,
            FullName = request.AdminFullName.Trim(),
            Role = UserRole.CompanyAdmin,
            IsActive = true
        };
        admin.PasswordHash = _passwordHasher.HashPassword(admin, request.Password);

        _db.Companies.Add(company);
        _db.Users.Add(admin);

        var authResponse = await IssueTokensAsync(admin, company, cancellationToken);
        _logger.LogInformation("Registered company {CompanyId} ({Slug}) with admin {UserId}",
            company.Id, company.Slug, admin.Id);

        return authResponse;
    }

    public async Task<AuthResponse> LoginAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        string normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, cancellationToken);

        if (user is null || !user.IsActive || !user.Company.IsActive)
        {
            _logger.LogWarning("Login failed for email {Email}: account missing or inactive", normalizedEmail);
            throw new UnauthorizedAccessException("Invalid credentials.");
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Login failed for user {UserId} ({Email}): invalid password", user.Id, normalizedEmail);
            throw new UnauthorizedAccessException("Invalid credentials.");
        }

        if (verifyResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
        }

        var response = await IssueTokensAsync(user, user.Company, cancellationToken);
        _logger.LogInformation("User logged in: UserId={UserId}, CompanyId={CompanyId}, Role={Role}",
            user.Id, user.CompanyId, user.Role);
        return response;
    }

    public async Task<AuthResponse> RefreshAsync(
        RefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        string tokenHash = JwtTokenService.HashToken(request.RefreshToken!);
        var existingToken = await _db.RefreshTokens
            .Include(rt => rt.User)
            .ThenInclude(u => u.Company)
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, cancellationToken);

        if (existingToken is null || !existingToken.IsActive || !existingToken.User.IsActive || !existingToken.User.Company.IsActive)
        {
            _logger.LogWarning("Token refresh failed: invalid or expired refresh token");
            throw new UnauthorizedAccessException("Invalid or expired refresh token.");
        }

        existingToken.RevokedAtUtc = DateTime.UtcNow;

        var response = await IssueTokensAsync(existingToken.User, existingToken.User.Company, cancellationToken);
        _logger.LogInformation("Token refreshed for UserId={UserId}, CompanyId={CompanyId}",
            existingToken.UserId, existingToken.User.CompanyId);
        return response;
    }

    public async Task LogoutAsync(string refreshToken, Guid userId, CancellationToken cancellationToken)
    {
        string tokenHash = JwtTokenService.HashToken(refreshToken);
        var token = await _db.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash && rt.UserId == userId, cancellationToken);

        if (token is not null && token.RevokedAtUtc is null)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
            await _db.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("User logged out and refresh token revoked: UserId={UserId}", userId);
        }
    }

    public async Task<UserProfileResponse> GetProfileAsync(Guid userId, Guid companyId, CancellationToken cancellationToken)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Company)
            .FirstOrDefaultAsync(u => u.Id == userId && u.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        return ToProfile(user, user.Company);
    }

    private async Task<AuthResponse> IssueTokensAsync(
        User user,
        Company company,
        CancellationToken cancellationToken)
    {
        var (accessToken, accessExpires) = _jwtTokenService.GenerateAccessToken(user);
        var (rawRefresh, refreshHash, refreshExpires) = _jwtTokenService.GenerateRefreshToken();

        _db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAtUtc = refreshExpires
        });

        await _db.SaveChangesAsync(cancellationToken);

        return new AuthResponse(
            accessToken,
            accessExpires,
            rawRefresh,
            refreshExpires,
            ToProfile(user, company));
    }

    private static UserProfileResponse ToProfile(User user, Company company) =>
        new(user.Id, user.CompanyId, company.Name, user.Email, user.FullName, user.Role, user.IsActive);

    private static string GenerateSlug(string name)
    {
        string slug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? "company" : slug[..Math.Min(slug.Length, 80)];
    }
}
