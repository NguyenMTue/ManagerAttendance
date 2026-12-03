using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public class CreateDepartmentDtoValidator : AbstractValidator<CreateDepartmentDto>
{
    public CreateDepartmentDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Department code is required.").MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Department name is required.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
        RuleFor(x => x.ManagerId).GreaterThan(0).When(x => x.ManagerId.HasValue);
    }
}

public class UpdateDepartmentDtoValidator : AbstractValidator<UpdateDepartmentDto>
{
    public UpdateDepartmentDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Department name is required.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
        RuleFor(x => x.ManagerId).GreaterThan(0).When(x => x.ManagerId.HasValue);
    }
}

public class CreatePositionDtoValidator : AbstractValidator<CreatePositionDto>
{
    public CreatePositionDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Position code is required.").MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Position name is required.").MaximumLength(150);
        RuleFor(x => x.Level).InclusiveBetween(1, 20).WithMessage("Level must be between 1 and 20.");
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
    }
}

public class UpdatePositionDtoValidator : AbstractValidator<UpdatePositionDto>
{
    public UpdatePositionDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Position name is required.").MaximumLength(150);
        RuleFor(x => x.Level).InclusiveBetween(1, 20).WithMessage("Level must be between 1 and 20.");
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
    }
}
