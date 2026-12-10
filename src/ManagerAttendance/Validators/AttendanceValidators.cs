using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public class CheckInDtoValidator : AbstractValidator<CheckInDto>
{
    public CheckInDtoValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes != null);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude.HasValue);
        RuleFor(x => x.DeviceInfo).MaximumLength(200).When(x => x.DeviceInfo != null);
    }
}

public class CheckOutDtoValidator : AbstractValidator<CheckOutDto>
{
    public CheckOutDtoValidator()
    {
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes != null);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90).When(x => x.Latitude.HasValue);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180).When(x => x.Longitude.HasValue);
        RuleFor(x => x.DeviceInfo).MaximumLength(200).When(x => x.DeviceInfo != null);
    }
}

public class UpdateAttendanceDtoValidator : AbstractValidator<UpdateAttendanceDto>
{
    public UpdateAttendanceDtoValidator()
    {
        RuleFor(x => x.ArrivalTime).NotEmpty().WithMessage("ArrivalTime is required.");
        RuleFor(x => x.DepartureTime)
            .GreaterThanOrEqualTo(x => x.ArrivalTime)
            .When(x => x.DepartureTime.HasValue)
            .WithMessage("DepartureTime must be on or after ArrivalTime.");
        RuleFor(x => x.Notes).MaximumLength(500).When(x => x.Notes != null);
        RuleFor(x => x.AuditReason).MaximumLength(300).When(x => x.AuditReason != null);
    }
}

public class AttendanceQueryParametersValidator : AbstractValidator<AttendanceQueryParameters>
{
    public AttendanceQueryParametersValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("Page must be at least 1.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("PageSize must be between 1 and 100.");
        RuleFor(x => x.FromDate)
            .LessThanOrEqualTo(x => x.ToDate)
            .When(x => x.FromDate.HasValue && x.ToDate.HasValue)
            .WithMessage("FromDate must be less than or equal to ToDate.");
        RuleFor(x => x.SortOrder)
            .Must(order => string.IsNullOrWhiteSpace(order) || order.Equals("asc", StringComparison.OrdinalIgnoreCase) || order.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("SortOrder must be 'asc' or 'desc'.");
    }
}
