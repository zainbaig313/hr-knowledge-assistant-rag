using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Authorization;

public interface ICurrentTenantService
{
    Guid? CompanyId { get; }
    Guid? UserId { get; }
    UserRole? Role { get; }
    bool IsAuthenticated { get; }
    Guid GetRequiredCompanyId();
    Guid GetRequiredUserId();
}
