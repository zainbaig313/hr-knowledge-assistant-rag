using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Data;
using HRKnowledgeBase.Models.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/companies")]
[Authorize(Policy = AuthorizationPolicies.CompanyAdminOnly)]
public sealed class CompaniesController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly ICurrentTenantService _tenant;

    public CompaniesController(ApplicationDbContext db, ICurrentTenantService tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    [HttpGet("me")]
    [ProducesResponseType(typeof(CompanyResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CompanyResponse>> GetMyCompany(CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        var company = await _db.Companies
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Company not found.");

        return Ok(new CompanyResponse(company.Id, company.Name, company.Slug, company.IsActive, company.CreatedAtUtc));
    }

    [HttpPut("me")]
    [ProducesResponseType(typeof(CompanyResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<CompanyResponse>> UpdateMyCompany(
        [FromBody] UpdateCompanyRequest request,
        CancellationToken cancellationToken)
    {
        Guid companyId = _tenant.GetRequiredCompanyId();
        var company = await _db.Companies
            .FirstOrDefaultAsync(c => c.Id == companyId, cancellationToken)
            ?? throw new KeyNotFoundException("Company not found.");

        company.Name = request.Name.Trim();
        await _db.SaveChangesAsync(cancellationToken);

        return Ok(new CompanyResponse(company.Id, company.Name, company.Slug, company.IsActive, company.CreatedAtUtc));
    }
}
