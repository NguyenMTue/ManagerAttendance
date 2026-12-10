using FluentValidation;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;

namespace ManagerAttendance.Validators;

public class CreateLeaveTypeDtoValidator : AbstractValidator<CreateLeaveTypeDto>
{
    public CreateLeaveTypeDtoValidator()
    {
        RuleFor(x => x.Code).NotEmpty().WithMessage("Leave type code is required.").MaximumLength(30);
        RuleFor(x => x.Name).NotEmpty().WithMessage("Leave type name is required.").MaximumLength(150);
        RuleFor(x => x.DefaultDaysPerYear).InclusiveBetween(0, 365);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description != null);
    }
}

public class UpsertLeaveBalanceDtoValidator : AbstractValidator<UpsertLeaveBalanceDto>
{
    public UpsertLeaveBalanceDtoValidator()
    {
        RuleFor(x => x.EmployeeId).GreaterThan(0);
        RuleFor(x => x.LeaveTypeId).GreaterThan(0);
        RuleFor(x => x.Year).InclusiveBetween(2000, 2100);
        RuleFor(x => x.EntitledDays).GreaterThanOrEqualTo(0);
    }
}

public class CreateLeaveRequestDtoValidator : AbstractValidator<CreateLeaveRequestDto>
{
    public CreateLeaveRequestDtoValidator()
    {
        RuleFor(x => x.LeaveTypeId).GreaterThan(0);
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate).WithMessage("EndDate must be on or after StartDate.");
        RuleFor(x => x.Session).IsInEnum().WithMessage("Session must be FullDay, Morning, or Afternoon.");
        RuleFor(x => x.EndDate)
            .Equal(x => x.StartDate)
            .When(x => x.Session != LeaveSession.FullDay)
            .WithMessage("Half-day leave requests must start and end on the same day.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Reason is required.").MaximumLength(500);
    }
}

public class LeaveRolloverRequestDtoValidator : AbstractValidator<LeaveRolloverRequestDto>
{
    public LeaveRolloverRequestDtoValidator()
    {
        RuleFor(x => x.TargetYear)
            .InclusiveBetween(2000, 2100)
            .When(x => x.TargetYear.HasValue);
        RuleFor(x => x.MaxCarryOverDays)
            .InclusiveBetween(0m, 30m)
            .WithMessage("MaxCarryOverDays must be between 0 and 30.");
    }
}

public class ReviewRequestDtoValidator : AbstractValidator<ReviewRequestDto>
{
    public ReviewRequestDtoValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes != null);
    }
}

public class LeaveRequestQueryParametersValidator : AbstractValidator<LeaveRequestQueryParameters>
{
    public LeaveRequestQueryParametersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.FromDate)
            .LessThanOrEqualTo(x => x.ToDate)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("FromDate must be less than or equal to ToDate.");
    }
}
