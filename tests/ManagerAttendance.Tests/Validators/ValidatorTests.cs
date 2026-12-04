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

    [Test]
    public void CreateWorkShiftDtoValidator_ShouldRejectInvalidTimesAndGracePeriod()
    {
        var validator = new CreateWorkShiftDtoValidator();

        var invalid = validator.Validate(new CreateWorkShiftDto
        {
            Code = "",
            Name = "Invalid Shift",
            StartTime = new TimeOnly(17, 0),
            EndTime = new TimeOnly(8, 0),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = null,
            GracePeriodMinutes = 150
        });

        invalid.IsValid.ShouldBeFalse();
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWorkShiftDto.Code));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWorkShiftDto.EndTime));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWorkShiftDto.BreakEnd));
        invalid.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWorkShiftDto.GracePeriodMinutes));

        var valid = validator.Validate(new CreateWorkShiftDto
        {
            Code = "SHIFT-STD",
            Name = "Standard Shift",
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0),
            GracePeriodMinutes = 15
        });

        valid.IsValid.ShouldBeTrue();
    }

    [Test]
    public void CreateLeaveAndOvertimeRequestValidators_ShouldValidateRangesAndReason()
    {
        var leaveValidator = new CreateLeaveRequestDtoValidator();
        var invalidLeave = leaveValidator.Validate(new CreateLeaveRequestDto
        {
            LeaveTypeId = 0,
            StartDate = new DateOnly(2026, 12, 10),
            EndDate = new DateOnly(2026, 12, 8),
            Reason = ""
        });
        invalidLeave.IsValid.ShouldBeFalse();
        invalidLeave.Errors.Count.ShouldBe(3);

        var otValidator = new CreateOvertimeRequestDtoValidator();
        var invalidOt = otValidator.Validate(new CreateOvertimeRequestDto
        {
            WorkDate = new DateOnly(2026, 12, 10),
            StartTime = new TimeOnly(20, 0),
            EndTime = new TimeOnly(19, 0),
            Reason = ""
        });
        invalidOt.IsValid.ShouldBeFalse();
        invalidOt.Errors.Count.ShouldBe(2);

        otValidator.Validate(new CreateOvertimeRequestDto
        {
            WorkDate = new DateOnly(2026, 12, 10),
            StartTime = new TimeOnly(18, 0),
            EndTime = new TimeOnly(20, 30),
            Reason = "Release support"
        }).IsValid.ShouldBeTrue();
    }

    [Test]
    public void OrganizationHolidayAndEmployeeValidators_ShouldEnforceBusinessConstraints()
    {
        var deptValidator = new CreateDepartmentDtoValidator();
        deptValidator.Validate(new CreateDepartmentDto { Code = "", Name = "IT", ManagerId = -1 }).IsValid.ShouldBeFalse();
        deptValidator.Validate(new CreateDepartmentDto { Code = "IT", Name = "Engineering", ManagerId = 1 }).IsValid.ShouldBeTrue();

        var posValidator = new CreatePositionDtoValidator();
        posValidator.Validate(new CreatePositionDto { Code = "DEV", Name = "Developer", Level = 25 }).IsValid.ShouldBeFalse();
        posValidator.Validate(new CreatePositionDto { Code = "DEV", Name = "Senior Developer", Level = 5 }).IsValid.ShouldBeTrue();

        var holidayValidator = new CreateHolidayDtoValidator();
        holidayValidator.Validate(new CreateHolidayDto { Name = "", Date = new DateOnly(2026, 1, 1) }).IsValid.ShouldBeFalse();
        holidayValidator.Validate(new CreateHolidayDto { Name = "New Year", Date = new DateOnly(2026, 1, 1), IsRecurringAnnually = true }).IsValid.ShouldBeTrue();

        var balanceValidator = new UpsertLeaveBalanceDtoValidator();
        balanceValidator.Validate(new UpsertLeaveBalanceDto { EmployeeId = 1, LeaveTypeId = 1, Year = 1990, EntitledDays = -2 }).IsValid.ShouldBeFalse();
        balanceValidator.Validate(new UpsertLeaveBalanceDto { EmployeeId = 1, LeaveTypeId = 1, Year = 2026, EntitledDays = 14 }).IsValid.ShouldBeTrue();

        var devValidator = new CreateDeveloperDtoValidator();
        devValidator.Validate(new CreateDeveloperDto
        {
            FirstName = "Tue",
            LastName = "Nguyen",
            Email = "tue@attendance.com",
            TechnicalDirection = "Backend",
            CodingSkillsFlag = "C#, PostgreSQL"
        }).IsValid.ShouldBeTrue();
    }
}
