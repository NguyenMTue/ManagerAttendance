using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public abstract class CreateEmployeeBaseDtoValidator<T> : AbstractValidator<T> where T : CreateEmployeeBaseDto
{
    protected CreateEmployeeBaseDtoValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().WithMessage("First name is required.").MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().WithMessage("Last name is required.").MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.").EmailAddress().WithMessage("Invalid email format.").MaximumLength(256);
        RuleFor(x => x.EmployeeCode).MaximumLength(30).When(x => x.EmployeeCode != null);
        RuleFor(x => x.PhoneNumber).MaximumLength(30).When(x => x.PhoneNumber != null);
        RuleFor(x => x.Address).MaximumLength(500).When(x => x.Address != null);
        RuleFor(x => x.AvatarUrl).MaximumLength(500).When(x => x.AvatarUrl != null);
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.Department).IsInEnum();
        RuleFor(x => x.Band).IsInEnum();
        RuleFor(x => x.EmploymentStatus).IsInEnum().When(x => x.EmploymentStatus.HasValue);
    }
}

public class CreateDeveloperDtoValidator : CreateEmployeeBaseDtoValidator<CreateDeveloperDto>
{
    public CreateDeveloperDtoValidator()
    {
        RuleFor(x => x.TechnicalDirection).NotEmpty().WithMessage("Technical direction is required.").MaximumLength(200);
        RuleFor(x => x.CodingSkillsFlag).NotEmpty().WithMessage("Coding skills are required.").MaximumLength(500);
    }
}

public class CreateQADtoValidator : CreateEmployeeBaseDtoValidator<CreateQADto>
{
    public CreateQADtoValidator()
    {
        RuleFor(x => x.TestingMethodology).NotEmpty().WithMessage("Testing methodology is required.").MaximumLength(200);
    }
}

public class CreateManagerDtoValidator : CreateEmployeeBaseDtoValidator<CreateManagerDto>
{
    public CreateManagerDtoValidator()
    {
        RuleFor(x => x.ManagerType).IsInEnum();
        RuleFor(x => x.ManagedDepartment).NotEmpty().WithMessage("Managed department is required.").MaximumLength(200);
    }
}

public class UpdateEmployeeDtoValidator : AbstractValidator<UpdateEmployeeDto>
{
    public UpdateEmployeeDtoValidator()
    {
        RuleFor(x => x.FirstName).NotEmpty().WithMessage("First name is required.").MaximumLength(100);
        RuleFor(x => x.LastName).NotEmpty().WithMessage("Last name is required.").MaximumLength(100);
        RuleFor(x => x.EmployeeCode).MaximumLength(30).When(x => x.EmployeeCode != null);
        RuleFor(x => x.PhoneNumber).MaximumLength(30).When(x => x.PhoneNumber != null);
        RuleFor(x => x.Address).MaximumLength(500).When(x => x.Address != null);
        RuleFor(x => x.AvatarUrl).MaximumLength(500).When(x => x.AvatarUrl != null);
        RuleFor(x => x.Gender).IsInEnum();
        RuleFor(x => x.Department).IsInEnum();
        RuleFor(x => x.Band).IsInEnum();
        RuleFor(x => x.EmploymentStatus).IsInEnum().When(x => x.EmploymentStatus.HasValue);
    }
}

public class PromoteEmployeeDtoValidator : AbstractValidator<PromoteEmployeeDto>
{
    public PromoteEmployeeDtoValidator()
    {
        RuleFor(x => x.Band).IsInEnum();
        RuleFor(x => x.Department).IsInEnum().When(x => x.Department.HasValue);
    }
}

public class UpdateEmployeeStatusDtoValidator : AbstractValidator<UpdateEmployeeStatusDto>
{
    public UpdateEmployeeStatusDtoValidator()
    {
        RuleFor(x => x.EmploymentStatus).IsInEnum().When(x => x.EmploymentStatus.HasValue);
        RuleFor(x => x.Reason).MaximumLength(500).When(x => x.Reason != null);
    }
}

public class EmployeeQueryParametersValidator : AbstractValidator<EmployeeQueryParameters>
{
    public EmployeeQueryParametersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("Page must be at least 1.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");
        RuleFor(x => x.SortOrder)
            .Must(order => string.IsNullOrWhiteSpace(order) || order.Equals("asc", StringComparison.OrdinalIgnoreCase) || order.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("SortOrder must be 'asc' or 'desc'.");
    }
}
