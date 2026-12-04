using System.Linq.Expressions;
using AutoMapper;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class WorkShiftAttendanceTests
{
    private Mock<IUnitOfWork> _unitOfWorkMock;
    private Mock<IEmployeeRepository> _employeeRepoMock;
    private Mock<IAttendanceRepository> _attendanceRepoMock;
    private Mock<IEmployeeScheduleRepository> _scheduleRepoMock;
    private Mock<IWorkShiftRepository> _workShiftRepoMock;
    private Mock<IHolidayRepository> _holidayRepoMock;
    private Mock<ILeaveRepository> _leaveRepoMock;
    private Mock<IOvertimeRepository> _overtimeRepoMock;
    private Mock<IMapper> _mapperMock;
    private AttendanceService _attendanceService;

    [SetUp]
    public void SetUp()
    {
        _unitOfWorkMock = new Mock<IUnitOfWork>();
        _employeeRepoMock = new Mock<IEmployeeRepository>();
        _attendanceRepoMock = new Mock<IAttendanceRepository>();
        _scheduleRepoMock = new Mock<IEmployeeScheduleRepository>();
        _workShiftRepoMock = new Mock<IWorkShiftRepository>();
        _holidayRepoMock = new Mock<IHolidayRepository>();
        _leaveRepoMock = new Mock<ILeaveRepository>();
        _overtimeRepoMock = new Mock<IOvertimeRepository>();
        _mapperMock = new Mock<IMapper>();

        _unitOfWorkMock.Setup(u => u.Employees).Returns(_employeeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.AttendanceRecords).Returns(_attendanceRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.EmployeeSchedules).Returns(_scheduleRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.WorkShifts).Returns(_workShiftRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Holidays).Returns(_holidayRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Leave).Returns(_leaveRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.Overtime).Returns(_overtimeRepoMock.Object);
        _unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        _mapperMock.Setup(m => m.Map<AttendanceRecordDto>(It.IsAny<AttendanceRecord>()))
            .Returns((AttendanceRecord rec) => new AttendanceRecordDto
            {
                Id = rec.Id,
                EmployeeId = rec.EmployeeId,
                WorkShiftId = rec.WorkShiftId,
                ArrivalTime = rec.ArrivalTime,
                DepartureTime = rec.DepartureTime,
                Status = rec.Status.ToString(),
                LateMinutes = rec.LateMinutes,
                EarlyLeaveMinutes = rec.EarlyLeaveMinutes,
                WorkingHours = rec.WorkingHours,
                OvertimeHours = rec.OvertimeHours,
                Notes = rec.Notes
            });

        _attendanceService = new AttendanceService(
            _unitOfWorkMock.Object,
            _mapperMock.Object,
            new Mock<ILogger<AttendanceService>>().Object);
    }

    [Test]
    public void EvaluateArrival_WithinGracePeriod_ShouldBePresentWithZeroLateMinutes()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            GracePeriodMinutes = 15
        };

        var (status, lateMinutes) = AttendanceService.EvaluateArrival(new TimeOnly(8, 45), shift);

        status.ShouldBe(AttendanceStatus.Present);
        lateMinutes.ShouldBe(0);
    }

    [Test]
    public void EvaluateArrival_AfterGracePeriod_ShouldBeLateWithExactLateMinutes()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            GracePeriodMinutes = 15
        };

        var (status, lateMinutes) = AttendanceService.EvaluateArrival(new TimeOnly(8, 50), shift);

        status.ShouldBe(AttendanceStatus.Late);
        lateMinutes.ShouldBe(20);
    }

    [Test]
    public void CalculateNetWorkingHours_FullDayWithLunchBreak_ShouldSubtractBreakDuration()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0)
        };

        var arrival = new DateTime(2026, 12, 3, 8, 30, 0);
        var departure = new DateTime(2026, 12, 3, 17, 30, 0);

        var hours = AttendanceService.CalculateNetWorkingHours(arrival, departure, shift);

        hours.ShouldBe(8.00m);
    }

    [Test]
    public async Task CheckOutAsync_WhenLeavingBeforeShiftEnd_ShouldComputeEarlyLeaveAndMarkLeftEarly()
    {
        var nowUtc = DateTime.UtcNow;
        var vnNow = TimeZoneHelper.GetVietnamTime(nowUtc);
        var vnDate = DateOnly.FromDateTime(vnNow);

        // Build a shift whose EndTime is strictly after current Vietnam time on the same calendar date.
        var endTime = vnNow.Hour < 23
            ? TimeOnly.FromDateTime(vnNow).AddHours(1)
            : new TimeOnly(23, 59);

        var shift = new WorkShift
        {
            Id = 3,
            Name = "Custom Shift",
            StartTime = new TimeOnly(0, 1),
            EndTime = endTime,
            GracePeriodMinutes = 15
        };

        var arrivalUtc = vnNow.Hour >= 2
            ? nowUtc.AddHours(-2)
            : nowUtc.AddMinutes(-10);

        var todayRecord = new AttendanceRecord
        {
            Id = 200,
            EmployeeId = 5,
            WorkShiftId = 3,
            WorkShift = shift,
            ArrivalTime = arrivalUtc,
            Status = AttendanceStatus.Present
        };

        _attendanceRepoMock.Setup(r => r.GetTodayAttendanceByEmployeeIdAsync(5, true, default))
            .ReturnsAsync(todayRecord);
        _overtimeRepoMock.Setup(r => r.GetApprovedOvertimeForDateAsync(5, vnDate, true, default))
            .ReturnsAsync((OvertimeRequest?)null);

        var result = await _attendanceService.CheckOutAsync(new CheckOutDto { EmployeeId = 5 });

        result.ShouldNotBeNull();
        result.Status.ShouldBe(AttendanceStatus.LeftEarly.ToString());
        result.EarlyLeaveMinutes.ShouldBeGreaterThan(0);
        result.WorkingHours.ShouldBeGreaterThan(0m);
    }

    [Test]
    public async Task CheckOutAsync_WithApprovedOvertime_ShouldComputeOvertimeHoursAndUpdateActualHours()
    {
        var nowUtc = DateTime.UtcNow;
        var vnNow = TimeZoneHelper.GetVietnamTime(nowUtc);
        var vnDate = DateOnly.FromDateTime(vnNow);

        var otStart = TimeOnly.FromDateTime(vnNow.AddMinutes(-45));
        var otEnd = vnNow.Hour < 23 ? TimeOnly.FromDateTime(vnNow.AddMinutes(15)) : new TimeOnly(23, 59);
        if (otStart >= otEnd)
        {
            otStart = new TimeOnly(0, 0);
            otEnd = new TimeOnly(23, 59);
        }

        var shift = new WorkShift
        {
            Id = 1,
            StartTime = new TimeOnly(0, 1),
            EndTime = new TimeOnly(0, 2),
            GracePeriodMinutes = 15
        };

        var approvedOt = new OvertimeRequest
        {
            Id = 88,
            EmployeeId = 6,
            WorkDate = vnDate,
            StartTime = otStart,
            EndTime = otEnd,
            PlannedHours = 1.00m,
            Status = RequestStatus.Approved
        };

        var todayRecord = new AttendanceRecord
        {
            Id = 201,
            EmployeeId = 6,
            WorkShiftId = 1,
            WorkShift = shift,
            ArrivalTime = nowUtc.AddHours(-2),
            Status = AttendanceStatus.Present
        };

        _attendanceRepoMock.Setup(r => r.GetTodayAttendanceByEmployeeIdAsync(6, true, default))
            .ReturnsAsync(todayRecord);
        _overtimeRepoMock.Setup(r => r.GetApprovedOvertimeForDateAsync(6, vnDate, true, default))
            .ReturnsAsync(approvedOt);

        var result = await _attendanceService.CheckOutAsync(new CheckOutDto { EmployeeId = 6 });

        result.ShouldNotBeNull();
        result.OvertimeHours.ShouldBeGreaterThan(0m);
        approvedOt.ActualHours.ShouldBe(result.OvertimeHours);
        _overtimeRepoMock.Verify(r => r.Update(approvedOt), Times.Once);
    }

    [Test]
    public async Task ProcessDailyAbsencesAsync_WhenHoliday_ShouldExemptAllEmployees()
    {
        var holidayDate = new DateOnly(2026, 9, 2);
        _holidayRepoMock.Setup(r => r.IsHolidayAsync(holidayDate, default)).ReturnsAsync(true);

        var result = await _attendanceService.ProcessDailyAbsencesAsync(holidayDate);

        result.IsHoliday.ShouldBeTrue();
        result.MarkedAbsentCount.ShouldBe(0);
        _attendanceRepoMock.Verify(r => r.AddRangeAsync(It.IsAny<IEnumerable<AttendanceRecord>>(), default), Times.Never);
    }

    [Test]
    public async Task ProcessDailyAbsencesAsync_ShouldExemptApprovedLeaveAndMarkUnexcusedAsAbsent()
    {
        var workDate = new DateOnly(2026, 12, 2); // Wednesday
        var employees = new List<Employee>
        {
            new Developer { Id = 1, IsActive = true, EmploymentStatus = EmploymentStatus.Active },
            new Developer { Id = 2, IsActive = true, EmploymentStatus = EmploymentStatus.Active },
            new QA { Id = 3, IsActive = true, EmploymentStatus = EmploymentStatus.Active }
        };

        _holidayRepoMock.Setup(r => r.IsHolidayAsync(workDate, default)).ReturnsAsync(false);
        _employeeRepoMock.Setup(r => r.FindAsync(It.IsAny<Expression<Func<Employee, bool>>>(), false, default))
            .ReturnsAsync(employees);
        _attendanceRepoMock.Setup(r => r.GetEmployeeIdsWithAttendanceOnDateAsync(workDate, default))
            .ReturnsAsync([1]);
        _leaveRepoMock.Setup(r => r.GetApprovedLeaveEmployeeIdsForDateAsync(workDate, default))
            .ReturnsAsync([2]);
        _workShiftRepoMock.Setup(r => r.GetDefaultShiftAsync(default))
            .ReturnsAsync(new WorkShift { Id = 10 });
        _scheduleRepoMock.Setup(r => r.GetEffectiveSchedulesForDateAsync(workDate, default))
            .ReturnsAsync(new Dictionary<int, EmployeeSchedule>());

        List<AttendanceRecord>? addedAbsences = null;
        _attendanceRepoMock.Setup(r => r.AddRangeAsync(It.IsAny<IEnumerable<AttendanceRecord>>(), default))
            .Callback<IEnumerable<AttendanceRecord>, CancellationToken>((recs, _) => addedAbsences = recs.ToList())
            .Returns(Task.CompletedTask);

        var result = await _attendanceService.ProcessDailyAbsencesAsync(workDate);

        result.IsHoliday.ShouldBeFalse();
        result.AlreadyRecordedCount.ShouldBe(1);
        result.ExemptOnLeaveCount.ShouldBe(1);
        result.MarkedAbsentCount.ShouldBe(1);
        addedAbsences.ShouldNotBeNull();
        addedAbsences.Count.ShouldBe(1);
        addedAbsences[0].EmployeeId.ShouldBe(3);
        addedAbsences[0].Status.ShouldBe(AttendanceStatus.Absent);
        addedAbsences[0].WorkShiftId.ShouldBe(10);
        _scheduleRepoMock.Verify(r => r.GetEffectiveSchedulesForDateAsync(workDate, default), Times.Once);
        _scheduleRepoMock.Verify(r => r.GetEffectiveScheduleAsync(It.IsAny<int>(), It.IsAny<DateOnly>(), default), Times.Never);
    }

    [Test]
    public void EvaluateArrival_BeforeShiftStart_ShouldBePresentWithZeroLateMinutes()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            GracePeriodMinutes = 15
        };

        var (status, lateMinutes) = AttendanceService.EvaluateArrival(new TimeOnly(8, 12), shift);

        status.ShouldBe(AttendanceStatus.Present);
        lateMinutes.ShouldBe(0);
    }

    [Test]
    public void EvaluateArrival_OneMinutePastGracePeriod_ShouldBeLateWithFullLateMinutes()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            GracePeriodMinutes = 15
        };

        var (status, lateMinutes) = AttendanceService.EvaluateArrival(new TimeOnly(8, 46), shift);

        status.ShouldBe(AttendanceStatus.Late);
        lateMinutes.ShouldBe(16);
    }

    [Test]
    public void CalculateNetWorkingHours_WhenShiftHasNoBreak_ShouldReturnTotalDuration()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = null,
            BreakEnd = null
        };

        var arrival = new DateTime(2026, 12, 3, 8, 30, 0);
        var departure = new DateTime(2026, 12, 3, 12, 45, 0);

        var hours = AttendanceService.CalculateNetWorkingHours(arrival, departure, shift);

        hours.ShouldBe(4.25m);
    }

    [Test]
    public void CalculateNetWorkingHours_WhenDepartedBeforeBreakStart_ShouldNotSubtractBreak()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0)
        };

        var arrival = new DateTime(2026, 12, 3, 8, 30, 0);
        var departure = new DateTime(2026, 12, 3, 11, 30, 0);

        var hours = AttendanceService.CalculateNetWorkingHours(arrival, departure, shift);

        hours.ShouldBe(3.00m);
    }

    [Test]
    public void CalculateNetWorkingHours_WhenDepartedDuringBreak_ShouldSubtractOnlyOverlappingBreak()
    {
        var shift = new WorkShift
        {
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0)
        };

        var arrival = new DateTime(2026, 12, 3, 8, 30, 0);
        var departure = new DateTime(2026, 12, 3, 12, 30, 0);

        var hours = AttendanceService.CalculateNetWorkingHours(arrival, departure, shift);

        // 4.0h elapsed minus 0.5h overlap with lunch break (12:00-12:30) = 3.5h
        hours.ShouldBe(3.50m);
    }

    [Test]
    public async Task CheckInAsync_WhenAlreadyCheckedInToday_ShouldThrowInvalidOperationException()
    {
        _employeeRepoMock.Setup(r => r.GetByIdAsync(12, default))
            .ReturnsAsync(new Developer { Id = 12, IsActive = true });
        _attendanceRepoMock.Setup(r => r.GetTodayAttendanceByEmployeeIdAsync(12, true, default))
            .ReturnsAsync(new AttendanceRecord { Id = 301, EmployeeId = 12, ArrivalTime = DateTime.UtcNow });

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await _attendanceService.CheckInAsync(new CheckInDto { EmployeeId = 12 }));
    }

    [Test]
    public async Task CheckInAsync_WhenLockAcquisitionFails_ShouldThrowConflictException()
    {
        var lockMock = new Mock<IDistributedLockService>();
        lockMock.Setup(l => l.AcquireLockAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), default))
            .ReturnsAsync((IAsyncDisposable?)null);

        _employeeRepoMock.Setup(r => r.GetByIdAsync(13, default))
            .ReturnsAsync(new Developer { Id = 13, IsActive = true });

        var svc = new AttendanceService(
            _unitOfWorkMock.Object,
            _mapperMock.Object,
            new Mock<ILogger<AttendanceService>>().Object,
            lockMock.Object);

        await Should.ThrowAsync<ConflictException>(async () =>
            await svc.CheckInAsync(new CheckInDto { EmployeeId = 13 }));
    }
}
