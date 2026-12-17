using System.ComponentModel.DataAnnotations;
using HRKnowledgeBase.Models.Enums;

namespace HRKnowledgeBase.Models.DTOs;

public sealed record CompanyResponse(
    Guid Id,
    string Name,
    string Slug,
    bool IsActive,
    DateTime CreatedAtUtc);

public sealed record UpdateCompanyRequest(
    [Required, MaxLength(200)] string Name);

public sealed record CreateEmployeeRequest(
    [Required, MaxLength(200)] string FullName,
    [Required, EmailAddress, MaxLength(256)] string Email,
    [Required, MinLength(8), MaxLength(128)] string TemporaryPassword,
    UserRole Role = UserRole.Employee);

public sealed record UpdateEmployeeRequest(
    [Required, MaxLength(200)] string FullName,
    UserRole Role,
    bool IsActive);

public sealed record EmployeeResponse(
    Guid Id,
    Guid CompanyId,
    string Email,
    string FullName,
    UserRole Role,
    bool IsActive,
    DateTime CreatedAtUtc);
