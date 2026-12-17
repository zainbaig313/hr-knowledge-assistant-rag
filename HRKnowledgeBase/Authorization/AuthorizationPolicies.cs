namespace HRKnowledgeBase.Authorization;

public static class AuthorizationPolicies
{
    public const string CompanyAdminOnly = "CompanyAdminOnly";
    public const string EmployeeOrAdmin = "EmployeeOrAdmin";
}
