using FluentValidation;
using ManagerAttendance.DTOs;

namespace ManagerAttendance.Validators;

public class CreateOfficeLocationDtoValidator : AbstractValidator<CreateOfficeLocationDto>
{
    public CreateOfficeLocationDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Location name is required.").MaximumLength(150);
        RuleFor(x => x.Address).MaximumLength(300).When(x => x.Address != null);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.AllowedRadiusMeters).InclusiveBetween(10, 50000);
        RuleFor(x => x.AllowedIpCidrs).MaximumLength(1000).When(x => x.AllowedIpCidrs != null);
    }
}

public class UpdateOfficeLocationDtoValidator : AbstractValidator<UpdateOfficeLocationDto>
{
    public UpdateOfficeLocationDtoValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Location name is required.").MaximumLength(150);
        RuleFor(x => x.Address).MaximumLength(300).When(x => x.Address != null);
        RuleFor(x => x.Latitude).InclusiveBetween(-90, 90);
        RuleFor(x => x.Longitude).InclusiveBetween(-180, 180);
        RuleFor(x => x.AllowedRadiusMeters).InclusiveBetween(10, 50000);
        RuleFor(x => x.AllowedIpCidrs).MaximumLength(1000).When(x => x.AllowedIpCidrs != null);
    }
}
