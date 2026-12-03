using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public class CreateHolidayDtoValidator : AbstractValidator<CreateHolidayDto>
{
    public CreateHolidayDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Holiday name is required.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
    }
}

public class UpdateHolidayDtoValidator : AbstractValidator<UpdateHolidayDto>
{
    public UpdateHolidayDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Holiday name is required.").MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
    }
}
