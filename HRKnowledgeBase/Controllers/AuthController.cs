using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Services.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private const string RefreshCookieName = "hrkb_refresh_token";
    private readonly AuthService _authService;
    private readonly ICurrentTenantService _tenant;

    public AuthController(AuthService authService, ICurrentTenantService tenant)
    {
        _authService = authService;
        _tenant = tenant;
    }

    [HttpPost("register-company")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResponse>> RegisterCompany(
        [FromBody] RegisterCompanyRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.RegisterCompanyAsync(request, cancellationToken);
        SetRefreshTokenCookie(response.RefreshToken, response.RefreshTokenExpiresAtUtc);
        return CreatedAtAction(nameof(Me), response);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _authService.LoginAsync(request, cancellationToken);
        SetRefreshTokenCookie(response.RefreshToken, response.RefreshTokenExpiresAtUtc);
        return Ok(response);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponse>> Refresh(
        [FromBody] RefreshTokenRequest? request,
        CancellationToken cancellationToken)
    {
        string? token = !string.IsNullOrWhiteSpace(request?.RefreshToken)
            ? request.RefreshToken
            : Request.Cookies[RefreshCookieName];

        if (string.IsNullOrWhiteSpace(token))
            throw new UnauthorizedAccessException("Refresh token is missing.");

        var response = await _authService.RefreshAsync(new RefreshTokenRequest(token), cancellationToken);
        SetRefreshTokenCookie(response.RefreshToken, response.RefreshTokenExpiresAtUtc);
        return Ok(response);
    }

    [HttpPost("logout")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeOrAdmin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(
        [FromBody] LogoutRequest? request,
        CancellationToken cancellationToken)
    {
        string? token = !string.IsNullOrWhiteSpace(request?.RefreshToken)
            ? request.RefreshToken
            : Request.Cookies[RefreshCookieName];

        if (!string.IsNullOrWhiteSpace(token))
        {
            await _authService.LogoutAsync(token, _tenant.GetRequiredUserId(), cancellationToken);
        }

        Response.Cookies.Delete(RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth"
        });
        return NoContent();
    }

    private void SetRefreshTokenCookie(string refreshToken, DateTime expiresAtUtc)
    {
        Response.Cookies.Append(RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAtUtc,
            Path = "/api/auth"
        });
    }

    [HttpGet("me")]
    [Authorize(Policy = AuthorizationPolicies.EmployeeOrAdmin)]
    [ProducesResponseType(typeof(UserProfileResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<UserProfileResponse>> Me(CancellationToken cancellationToken)
    {
        var profile = await _authService.GetProfileAsync(
            _tenant.GetRequiredUserId(),
            _tenant.GetRequiredCompanyId(),
            cancellationToken);
        return Ok(profile);
    }
}
