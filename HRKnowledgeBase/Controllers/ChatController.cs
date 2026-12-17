using HRKnowledgeBase.Authorization;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HRKnowledgeBase.Controllers;

[ApiController]
[Route("api/chat")]
[Authorize(Policy = AuthorizationPolicies.EmployeeOrAdmin)]
public sealed class ChatController : ControllerBase
{
    private readonly RagChatService _chatService;
    private readonly ICurrentTenantService _tenant;

    public ChatController(RagChatService chatService, ICurrentTenantService tenant)
    {
        _chatService = chatService;
        _tenant = tenant;
    }

    [HttpPost("ask")]
    [ProducesResponseType(typeof(AskQuestionResponse), StatusCodes.Status200OK)]
    public async Task<ActionResult<AskQuestionResponse>> Ask(
        [FromBody] AskQuestionRequest request,
        CancellationToken cancellationToken)
    {
        var response = await _chatService.AskAsync(
            _tenant.GetRequiredCompanyId(),
            _tenant.GetRequiredUserId(),
            request,
            cancellationToken);
        return Ok(response);
    }

    [HttpGet("conversations")]
    [ProducesResponseType(typeof(IReadOnlyList<ConversationSummaryDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ConversationSummaryDto>>> ListConversations(
        CancellationToken cancellationToken)
    {
        var conversations = await _chatService.ListConversationsAsync(
            _tenant.GetRequiredCompanyId(),
            _tenant.GetRequiredUserId(),
            cancellationToken);
        return Ok(conversations);
    }

    [HttpGet("conversations/{id:guid}")]
    [ProducesResponseType(typeof(ConversationDetailDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<ConversationDetailDto>> GetConversation(
        Guid id,
        CancellationToken cancellationToken)
    {
        var conversation = await _chatService.GetConversationAsync(
            _tenant.GetRequiredCompanyId(),
            _tenant.GetRequiredUserId(),
            id,
            cancellationToken);
        return Ok(conversation);
    }

    [HttpDelete("conversations/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteConversation(
        Guid id,
        CancellationToken cancellationToken)
    {
        await _chatService.DeleteConversationAsync(
            _tenant.GetRequiredCompanyId(),
            _tenant.GetRequiredUserId(),
            id,
            cancellationToken);
        return NoContent();
    }
}
