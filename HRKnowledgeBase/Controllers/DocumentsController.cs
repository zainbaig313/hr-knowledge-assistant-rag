using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Services.Documents;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize(Policy = AuthorizationPolicies.CompanyAdminOnly)]
public sealed class DocumentsController : ControllerBase
{
    private readonly DocumentService _documentService;
    private readonly ICurrentTenantService _tenant;

    public DocumentsController(DocumentService documentService, ICurrentTenantService tenant)
    {
        _documentService = documentService;
        _tenant = tenant;
    }

    [HttpPost]
    [RequestSizeLimit(10 * 1024 * 1024 + 65536)]
    [ProducesResponseType(typeof(DocumentUploadResponse), StatusCodes.Status202Accepted)]
    public async Task<ActionResult<DocumentUploadResponse>> Upload(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var result = await _documentService.UploadAsync(
            _tenant.GetRequiredCompanyId(),
            _tenant.GetRequiredUserId(),
            file,
            cancellationToken);

        return AcceptedAtAction(nameof(GetStatus), new { id = result.Id }, result);
    }

    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<DocumentResponse>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DocumentResponse>>> List(CancellationToken cancellationToken)
    {
        var docs = await _documentService.ListAsync(_tenant.GetRequiredCompanyId(), cancellationToken);
        return Ok(docs);
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DocumentResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var doc = await _documentService.GetByIdAsync(_tenant.GetRequiredCompanyId(), id, cancellationToken);
        return Ok(doc);
    }

    [HttpGet("{id:guid}/status")]
    [ProducesResponseType(typeof(DocumentStatusResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<DocumentStatusResponse>> GetStatus(Guid id, CancellationToken cancellationToken)
    {
        var status = await _documentService.GetStatusAsync(_tenant.GetRequiredCompanyId(), id, cancellationToken);
        return Ok(status);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await _documentService.DeleteAsync(_tenant.GetRequiredCompanyId(), id, cancellationToken);
        return NoContent();
    }
}
