using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthorizationPolicies.CompanyAdminOnly)]
public sealed class UsersController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentTenantService _tenant;
    private readonly IPasswordHasher<User> _passwordHasher;

    public UsersController(
        ApplicationDbContext db,
        ICurrentTenantService tenant,
        IPasswordHasher<User> passwordHasher)
    {
        _db = db;
        _tenant = tenant;
        _passwordHasher = passwordHasher;
    }

    [HttpPost]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status201Created)]
    public async Task<ActionResult<EmployeeResponse>> CreateEmployee(
        [FromBody] CreateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        string email = request.Email.Trim().ToLowerInvariant();

        bool exists = await _db.Users.AnyAsync(u => u.Email == email, cancellationToken);
        if (exists)
            throw new ArgumentException("A user with this email already exists.");

        var user = new User
        {
            CompanyId = companyId,
            Email = email,
            FullName = request.FullName.Trim(),
            Role = request.Role,
            IsActive = true
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.TemporaryPassword);

        _db.Users.Add(user);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetEmployees), ToDto(user));
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<EmployeeResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<EmployeeResponse>>> GetEmployees(CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        var users = await _db.Users
            .AsNoTracking()
            .Where(u => u.CompanyId == companyId)
            .OrderBy(u => u.FullName)
            .Select(u => new EmployeeResponse(u.Id, u.CompanyId, u.Email, u.FullName, u.Role, u.IsActive, u.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(users);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(EmployeeResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<EmployeeResponse>> UpdateEmployee(
        Guid id,
        [FromBody] UpdateEmployeeRequest request,
        CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee not found.");

        user.FullName = request.FullName.Trim();
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(ToDto(user));
    }

    [HttpPatch("{id:guid}/deactivate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeactivateEmployee(Guid id, CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        Guid currentUserId = _tenant.GetRequiredUserId();
        if (id == currentUserId)
            throw new ArgumentException("You cannot deactivate your own account.");

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Id == id && u.CompanyId == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Employee not found.");

        user.IsActive = false;
        var activeTokens = await _db.RefreshTokens
            .Where(rt => rt.UserId == user.Id && rt.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);
        foreach (var token in activeTokens)
        {
            token.RevokedAtUtc = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static EmployeeResponse ToDto(User u) =>
        new(u.Id, u.CompanyId, u.Email, u.FullName, u.Role, u.IsActive, u.CreatedAtUtc);
}
