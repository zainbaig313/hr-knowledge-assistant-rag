using System.ComponentModel.DataAnnotations;
using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Models.DTOs;

public sealed record RegisterCompanyRequest(
    [Required, MaxLength(200)] string CompanyName,
    [Required, MaxLength(200)] string AdminFullName,
    [Required, EmailAddress, MaxLength(256)] string AdminEmail,
    [Required, MinLength(8), MaxLength(128)] string Password);

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RefreshTokenRequest(
    [Required] string RefreshToken);

public sealed record LogoutRequest(
    [Required] string RefreshToken);

public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    UserProfileResponse User);

public sealed record UserProfileResponse(
    Guid UserId,
    Guid CompanyId,
    string CompanyName,
    string Email,
    string FullName,
    UserRole Role,
    bool IsActive);
