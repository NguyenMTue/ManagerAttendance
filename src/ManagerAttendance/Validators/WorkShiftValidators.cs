using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public class CreateWorkShiftDtoValidator : AbstractValidator<CreateWorkShiftDto>
{
    public CreateWorkShiftDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Shift code is required.").MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Shift name is required.").MaximumLength(150);
        RuleFor(x => x.EndTime)
            .GreaterThan(x => x.StartTime)
            .When(x => !x.IsOvernight)
            .WithMessage("EndTime must be after StartTime.");
        RuleFor(x => x.EndTime)
            .LessThan(x => x.StartTime)
            .When(x => x.IsOvernight)
            .WithMessage("Overnight shift EndTime must be earlier than StartTime (crosses midnight).");
        RuleFor(x => x.GracePeriodMinutes).InclusiveBetween(0, 120).WithMessage("GracePeriodMinutes must be between 0 and 120.");
        RuleFor(x => x.BreakStart)
            .NotNull().When(x => x.BreakEnd.HasValue).WithMessage("BreakStart is required when BreakEnd is set.");
        RuleFor(x => x.BreakEnd)
            .NotNull().When(x => x.BreakStart.HasValue).WithMessage("BreakEnd is required when BreakStart is set.");
        RuleFor(x => x.BreakEnd)
            .GreaterThan(x => x.BreakStart)
            .When(x => !x.IsOvernight && x.BreakStart.HasValue && x.BreakEnd.HasValue)
            .WithMessage("BreakEnd must be after BreakStart.");
    }
}

public class UpdateWorkShiftDtoValidator : AbstractValidator<UpdateWorkShiftDto>
{
    public UpdateWorkShiftDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Shift name is required.").MaximumLength(150);
        RuleFor(x => x.EndTime)
            .GreaterThan(x => x.StartTime)
            .When(x => !x.IsOvernight)
            .WithMessage("EndTime must be after StartTime.");
        RuleFor(x => x.EndTime)
            .LessThan(x => x.StartTime)
            .When(x => x.IsOvernight)
            .WithMessage("Overnight shift EndTime must be earlier than StartTime (crosses midnight).");
        RuleFor(x => x.GracePeriodMinutes).InclusiveBetween(0, 120).WithMessage("GracePeriodMinutes must be between 0 and 120.");
        RuleFor(x => x.BreakStart)
            .NotNull().When(x => x.BreakEnd.HasValue).WithMessage("BreakStart is required when BreakEnd is set.");
        RuleFor(x => x.BreakEnd)
            .NotNull().When(x => x.BreakStart.HasValue).WithMessage("BreakEnd is required when BreakStart is set.");
        RuleFor(x => x.BreakEnd)
            .GreaterThan(x => x.BreakStart)
            .When(x => !x.IsOvernight && x.BreakStart.HasValue && x.BreakEnd.HasValue)
            .WithMessage("BreakEnd must be after BreakStart.");
    }
}

public class CreateEmployeeScheduleDtoValidator : AbstractValidator<CreateEmployeeScheduleDto>
{
    public CreateEmployeeScheduleDtoValidator()
    {
        RuleFor(x => x.EmployeeId).GreaterThan(0);
        RuleFor(x => x.WorkShiftId).GreaterThan(0);
        RuleFor(x => x.EffectiveTo)
            .GreaterThanOrEqualTo(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithMessage("EffectiveTo must be on or after EffectiveFrom.");
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes != null);
    }
}
