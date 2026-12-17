using System.Security.Claims;
using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Authorization;

public sealed class CurrentTenantService : ICurrentTenantService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentTenantService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public Guid? CompanyId
    {
        get
        {
            string? value = User?.FindFirstValue("company_id");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public Guid? UserId
    {
        get
        {
            string? value = User?.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User?.FindFirstValue("sub");
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public UserRole? Role
    {
        get
        {
            string? value = User?.FindFirstValue(ClaimTypes.Role);
            return Enum.TryParse<UserRole>(value, out var role) ? role : null;
        }
    }

    public Guid GetRequiredCompanyId() =>
        CompanyId ?? throw new UnauthorizedAccessException("Authenticated company context is missing.");

    public Guid GetRequiredUserId() =>
        UserId ?? throw new UnauthorizedAccessException("Authenticated user context is missing.");
}
