using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Services.Evaluation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/evaluation")]
[Authorize(Policy = AuthorizationPolicies.CompanyAdminOnly)]
public sealed class EvaluationController : ControllerBase
{
    private readonly EvaluationService _evaluationService;
    private readonly ICurrentTenantService _tenant;

    public EvaluationController(EvaluationService evaluationService, ICurrentTenantService tenant)
    {
        _evaluationService = evaluationService;
        _tenant = tenant;
    }

    [HttpPost("run")]
    [ProducesResponseType(typeof(EvaluationRunReport), StatusCodes.Status200OK)]
    public async Task<ActionResult<EvaluationRunReport>> Run(CancellationToken cancellationToken)
    {
        var report = await _evaluationService.RunAsync(_tenant.GetRequiredCompanyId(), cancellationToken);
        return Ok(report);
    }

    [HttpGet("results")]
    [ProducesResponseType(typeof(EvaluationRunReport), StatusCodes.Status200OK)]
    public ActionResult<EvaluationRunReport> GetResults()
    {
        var report = _evaluationService.GetLastReport(_tenant.GetRequiredCompanyId())
            ?? throw new KeyNotFoundException("No evaluation run found for your company.");
        return Ok(report);
    }
}
