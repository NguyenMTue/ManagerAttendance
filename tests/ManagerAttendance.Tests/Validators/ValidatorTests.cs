using ManagerAttendance.DTOs;
using ManagerAttendance.Validators;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Validators;

[TestFixture]
public class ValidatorTests
{
    [Test]
    public void RegisterDtoValidator_WhenInvalidEmailWeakPasswordOrManagerType_ShouldFail()
    {
        var validator = new RegisterDtoValidator();
        var dto = new RegisterDto
        {
            Email = "not-an-email",
            Password = "abc",
            FirstName = "",
            LastName = "Test",
            EmployeeType = "Manager"
        };

        var result = validator.Validate(dto);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RegisterDto.Email));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RegisterDto.Password));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RegisterDto.FirstName));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RegisterDto.EmployeeType));
    }

    [Test]
    public void RegisterDtoValidator_WhenValidDeveloperInput_ShouldPass()
    {
        var validator = new RegisterDtoValidator();
        var dto = new RegisterDto
        {
            Email = "valid.dev@attendance.com",
            Password = "Password1",
            FirstName = "Valid",
            LastName = "Dev",
            EmployeeType = "Developer"
        };

        var result = validator.Validate(dto);

        result.IsValid.ShouldBeTrue();
    }

    [Test]
    public void EmployeeQueryParametersValidator_WhenOutOfRange_ShouldFail()
    {
        var validator = new EmployeeQueryParametersValidator();
        var dto = new EmployeeQueryParameters
        {
            Page = 0,
            PageSize = 200,
            SortOrder = "invalid"
        };

        var result = validator.Validate(dto);

        result.IsValid.ShouldBeFalse();
        result.Errors.Count.ShouldBe(3);
    }

    [Test]
    public void AttendanceQueryParametersValidator_WhenFromDateAfterToDate_ShouldFail()
    {
        var validator = new AttendanceQueryParametersValidator();
        var dto = new AttendanceQueryParameters
        {
            Page = 1,
            PageSize = 20,
            FromDate = new DateTime(2026, 12, 10),
            ToDate = new DateTime(2026, 12, 5)
        };

        var result = validator.Validate(dto);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AttendanceQueryParameters.FromDate));
    }

    [Test]
    public void ChangePasswordDtoValidator_WhenConfirmMismatchOrSamePassword_ShouldFail()
    {
        var validator = new ChangePasswordDtoValidator();
        var dto = new ChangePasswordDto
        {
            CurrentPassword = "Password1",
            NewPassword = "Password1",
            ConfirmNewPassword = "Password2"
        };

        var result = validator.Validate(dto);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangePasswordDto.NewPassword));
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangePasswordDto.ConfirmNewPassword));
    }

    [Test]
    public void AuditLogQueryParametersValidator_WhenInvalidOrValid_ShouldValidateProperly()
    {
        var validator = new AuditLogQueryParametersValidator();

        var invalid = validator.Validate(new AuditLogQueryParameters
        {
            Page = 0,
            PageSize = 150,
            FromDate = new DateTime(2026, 12, 10),
            ToDate = new DateTime(2026, 12, 5)
        });
        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.Count.ShouldBe(3);

        var valid = validator.Validate(new AuditLogQueryParameters
        {
            Page = 1,
            PageSize = 50,
            FromDate = new DateTime(2026, 12, 1),
            ToDate = new DateTime(2026, 12, 5)
        });
        valid.IsValid.ShouldBeTrue();
    }

    [Test]
    public void NotificationQueryParametersValidator_WhenOutOfRangeOrValid_ShouldValidateProperly()
    {
        var validator = new NotificationQueryParametersValidator();

        var invalid = validator.Validate(new NotificationQueryParameters
        {
            Page = -1,
            PageSize = 0
        });
        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.Count.ShouldBe(2);

        var valid = validator.Validate(new NotificationQueryParameters
        {
            Page = 2,
            PageSize = 20
        });
        valid.IsValid.ShouldBeTrue();
    }
}
