using FluentValidation;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;

namespace ManagerAttendance.Validators;

public class CreateAttendanceCorrectionDtoValidator : AbstractValidator<CreateAttendanceCorrectionDto>
{
    public CreateAttendanceCorrectionDtoValidator()
    {
        RuleFor(x => x.CorrectionType).IsInEnum().WithMessage("Invalid CorrectionType.");
        RuleFor(x => x.Reason).NotEmpty().WithMessage("Reason is required.").MaximumLength(500);
        RuleFor(x => x.RequestedArrivalTime)
            .NotNull()
            .When(x => x.CorrectionType is CorrectionType.ForgotCheckIn or CorrectionType.MissingRecord)
            .WithMessage("RequestedArrivalTime is required for ForgotCheckIn or MissingRecord.");
        RuleFor(x => x.RequestedDepartureTime)
            .NotNull()
            .When(x => x.CorrectionType is CorrectionType.ForgotCheckOut or CorrectionType.MissingRecord)
            .WithMessage("RequestedDepartureTime is required for ForgotCheckOut or MissingRecord.");
        RuleFor(x => x)
            .Must(x => x.RequestedArrivalTime.HasValue || x.RequestedDepartureTime.HasValue)
            .When(x => x.CorrectionType == CorrectionType.WrongTime)
            .WithMessage("At least RequestedArrivalTime or RequestedDepartureTime must be provided for WrongTime.");
        RuleFor(x => x.RequestedDepartureTime)
            .GreaterThanOrEqualTo(x => x.RequestedArrivalTime!.Value)
            .When(x => x.RequestedArrivalTime.HasValue && x.RequestedDepartureTime.HasValue)
            .WithMessage("RequestedDepartureTime must be on or after RequestedArrivalTime.");
    }
}

public class AttendanceCorrectionQueryParametersValidator : AbstractValidator<AttendanceCorrectionQueryParameters>
{
    public AttendanceCorrectionQueryParametersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
        RuleFor(x => x.FromDate)
            .LessThanOrEqualTo(x => x.ToDate)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("FromDate must be less than or equal to ToDate.");
    }
}
