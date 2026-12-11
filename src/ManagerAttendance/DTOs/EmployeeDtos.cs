using ManagerAttendance.Enums;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace ManagerAttendance.DTOs;

public class EmployeeDto
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? AvatarUrl { get; set; }
    public DateOnly? HireDate { get; set; }
    public GenderType Gender { get; set; }
    public DepartmentType Department { get; set; }
    public BandType Band { get; set; }
    public int? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public int? PositionId { get; set; }
    public string? PositionName { get; set; }
    public int? DirectManagerId { get; set; }
    public string? DirectManagerName { get; set; }
    public EmploymentStatus EmploymentStatus { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public string EmployeeType { get; set; } = string.Empty;

    // Developer Specific
    public string? TechnicalDirection { get; set; }
    public string? CodingSkillsFlag { get; set; }

    // QA Specific
    public string? TestingMethodology { get; set; }
    public bool? AutomationSkills { get; set; }

    // Manager Specific
    public ManagerType? ManagerType { get; set; }
    public string? ManagedDepartment { get; set; }
}

public class CreateEmployeeBaseDto
{
    public string UserId { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? AvatarUrl { get; set; }
    public DateOnly? HireDate { get; set; }
    public GenderType Gender { get; set; } = GenderType.Male;
    public DepartmentType Department { get; set; } = DepartmentType.Development;
    public BandType Band { get; set; } = BandType.Junior;
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? DirectManagerId { get; set; }
    public EmploymentStatus? EmploymentStatus { get; set; }
}

public class CreateDeveloperDto : CreateEmployeeBaseDto
{
    public string TechnicalDirection { get; set; } = string.Empty;
    public string CodingSkillsFlag { get; set; } = string.Empty;
}

public class CreateQADto : CreateEmployeeBaseDto
{
    public CreateQADto()
    {
        Department = DepartmentType.QA;
    }

    public string TestingMethodology { get; set; } = string.Empty;
    public bool AutomationSkills { get; set; }
}

public class CreateManagerDto : CreateEmployeeBaseDto
{
    public CreateManagerDto()
    {
        Department = DepartmentType.Management;
        Band = BandType.Senior;
    }

    public ManagerType ManagerType { get; set; } = ManagerType.Technical;
    public string ManagedDepartment { get; set; } = string.Empty;
}

public class UpdateEmployeeDto
{
    public string? EmployeeCode { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Address { get; set; }
    public string? AvatarUrl { get; set; }
    public DateOnly? HireDate { get; set; }
    public GenderType Gender { get; set; }
    public DepartmentType Department { get; set; }
    public BandType Band { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public int? DirectManagerId { get; set; }
    public EmploymentStatus? EmploymentStatus { get; set; }
    public bool IsActive { get; set; } = true;

    // Derived Specific (Optional)
    public string? TechnicalDirection { get; set; }
    public string? CodingSkillsFlag { get; set; }
    public string? TestingMethodology { get; set; }
    public bool? AutomationSkills { get; set; }
    public ManagerType? ManagerType { get; set; }
    public string? ManagedDepartment { get; set; }
}

public class PromoteEmployeeDto
{
    public BandType Band { get; set; }
    public DepartmentType? Department { get; set; }
}

public class UpdateEmployeeStatusDto
{
    public bool IsActive { get; set; }
    public EmploymentStatus? EmploymentStatus { get; set; }
    public string? Reason { get; set; }
}

public class ExcelImportResultDto
{
    public bool IsDryRun { get; set; }
    public int TotalRows { get; set; }
    public int SuccessCount { get; set; }
    public int ErrorCount { get; set; }
    public List<ExcelRowErrorDto> Errors { get; set; } = new();
    public List<EmployeeDto> ImportedEmployees { get; set; } = new();
}

public class ExcelRowErrorDto
{
    public int RowIndex { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public string RawData { get; set; } = string.Empty;
}

public class EmployeeQueryParameters
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? Search { get; set; }
    public DepartmentType? Department { get; set; }
    public int? DepartmentId { get; set; }
    public int? PositionId { get; set; }
    public BandType? Band { get; set; }
    public EmploymentStatus? EmploymentStatus { get; set; }
    public bool? IsActive { get; set; }
    public string? EmployeeType { get; set; }
    public string? SortBy { get; set; }
    public string? SortOrder { get; set; }
    [BindNever]
    public int? ScopedManagerId { get; set; }
    [BindNever]
    public int? ScopedDepartmentId { get; set; }
}
