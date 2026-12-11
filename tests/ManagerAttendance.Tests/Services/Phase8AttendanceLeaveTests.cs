using AutoMapper;
using ManagerAttendance.BackgroundJobs;
using ManagerAttendance.Common;
using ManagerAttendance.Configuration;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class Phase8AttendanceLeaveTests
{
    [Test]
    public void LocationValidationHelper_ShouldVerifyGpsRadiusAndIpCidrAndEnforceModes()
    {
        // Head office around Ben Thanh Market, HCMC
        var office = new OfficeLocation
        {
            Id = 1,
            Name = "HCMC HQ",
            Latitude = 10.7721,
            Longitude = 106.6983,
            AllowedRadiusMeters = 200,
            AllowedIpCidrs = "10.20.0.0/16, 2001:db8::/32, 127.0.0.1",
            IsActive = true
        };

        var closeDistance = LocationValidationHelper.CalculateHaversineDistanceMeters(10.7725, 106.6985, office.Latitude, office.Longitude);
        closeDistance.ShouldBeLessThan(200);

        var farDistance = LocationValidationHelper.CalculateHaversineDistanceMeters(21.0285, 105.8542, office.Latitude, office.Longitude);
        farDistance.ShouldBeGreaterThan(1_000_000);

        LocationValidationHelper.IsIpAllowed("10.20.5.42", office.AllowedIpCidrs).ShouldBeTrue();
        LocationValidationHelper.IsIpAllowed("2001:db8::1", office.AllowedIpCidrs).ShouldBeTrue();
        LocationValidationHelper.IsIpAllowed("::1", office.AllowedIpCidrs).ShouldBeTrue();
        LocationValidationHelper.IsIpAllowed("192.168.100.5", office.AllowedIpCidrs).ShouldBeFalse();

        // Disabled mode bypasses checks
        LocationValidationHelper.EvaluateLocation("192.168.100.5", null, null, [office], AttendanceSecuritySettings.ModeDisabled)
            .ShouldBe(LocationValidationStatus.NotRequired);

        // Allowed IP => Verified
        LocationValidationHelper.EvaluateLocation("10.20.1.5", null, null, [office], AttendanceSecuritySettings.ModeStrictBlock)
            .ShouldBe(LocationValidationStatus.Verified);

        // Close GPS => Verified even on external IP
        LocationValidationHelper.EvaluateLocation("192.168.100.5", 10.7722, 106.6984, [office], AttendanceSecuritySettings.ModeWarnOnly)
            .ShouldBe(LocationValidationStatus.Verified);

        // Far GPS => OutsideGeofence
        LocationValidationHelper.EvaluateLocation("192.168.100.5", 21.0285, 105.8542, [office], AttendanceSecuritySettings.ModeWarnOnly)
            .ShouldBe(LocationValidationStatus.OutsideGeofence);

        // Untrusted IP without GPS => UntrustedIp
        LocationValidationHelper.EvaluateLocation("192.168.100.5", null, null, [office], AttendanceSecuritySettings.ModeWarnOnly)
            .ShouldBe(LocationValidationStatus.UntrustedIp);
    }

    [Test]
    public async Task AttendanceService_CheckInAsync_ShouldEnforceStrictBlockAndFlagWarnOnly()
    {
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var empRepoMock = new Mock<IEmployeeRepository>();
        var attRepoMock = new Mock<IAttendanceRepository>();
        var locRepoMock = new Mock<IOfficeLocationRepository>();
        var schedRepoMock = new Mock<IEmployeeScheduleRepository>();
        var shiftRepoMock = new Mock<IWorkShiftRepository>();
        var mapperMock = new Mock<IMapper>();

        unitOfWorkMock.Setup(u => u.Employees).Returns(empRepoMock.Object);
        unitOfWorkMock.Setup(u => u.AttendanceRecords).Returns(attRepoMock.Object);
        unitOfWorkMock.Setup(u => u.OfficeLocations).Returns(locRepoMock.Object);
        unitOfWorkMock.Setup(u => u.EmployeeSchedules).Returns(schedRepoMock.Object);
        unitOfWorkMock.Setup(u => u.WorkShifts).Returns(shiftRepoMock.Object);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var emp = new Developer { Id = 7, FirstName = "Tuan", LastName = "Pham", IsActive = true };
        empRepoMock.Setup(r => r.GetByIdAsync(7, default)).ReturnsAsync(emp);
        attRepoMock.Setup(r => r.GetTodayAttendanceByEmployeeIdAsync(7, true, default)).ReturnsAsync((AttendanceRecord?)null);
        locRepoMock.Setup(r => r.GetActiveLocationsAsync(default)).ReturnsAsync(
        [
            new OfficeLocation
            {
                Id = 1,
                Name = "HQ",
                Latitude = 10.7721,
                Longitude = 106.6983,
                AllowedRadiusMeters = 150,
                AllowedIpCidrs = "10.0.0.0/8",
                IsActive = true
            }
        ]);
        shiftRepoMock.Setup(r => r.GetDefaultShiftAsync(default)).ReturnsAsync(AttendanceService.FallbackShift);

        mapperMock.Setup(m => m.Map<AttendanceRecordDto>(It.IsAny<AttendanceRecord>()))
            .Returns((AttendanceRecord rec) => new AttendanceRecordDto
            {
                Id = rec.Id,
                EmployeeId = rec.EmployeeId,
                Status = rec.Status.ToString(),
                LocationValidationStatus = rec.LocationValidationStatus.ToString(),
                CheckInIp = rec.CheckInIp
            });

        var strictService = new AttendanceService(
            unitOfWorkMock.Object,
            mapperMock.Object,
            new Mock<ILogger<AttendanceService>>().Object,
            securitySettings: Options.Create(new AttendanceSecuritySettings { EnforcementMode = AttendanceSecuritySettings.ModeStrictBlock }));

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await strictService.CheckInAsync(new CheckInDto
            {
                EmployeeId = 7,
                ClientIp = "203.113.1.2",
                Latitude = 21.0285,
                Longitude = 105.8542
            }));

        var warnService = new AttendanceService(
            unitOfWorkMock.Object,
            mapperMock.Object,
            new Mock<ILogger<AttendanceService>>().Object,
            securitySettings: Options.Create(new AttendanceSecuritySettings { EnforcementMode = AttendanceSecuritySettings.ModeWarnOnly }));

        AttendanceRecord? captured = null;
        attRepoMock.Setup(r => r.AddAsync(It.IsAny<AttendanceRecord>(), default))
            .Callback<AttendanceRecord, CancellationToken>((rec, _) => captured = rec)
            .Returns(Task.CompletedTask);

        var result = await warnService.CheckInAsync(new CheckInDto
        {
            EmployeeId = 7,
            ClientIp = "203.113.1.2",
            Latitude = 21.0285,
            Longitude = 105.8542
        });

        result.LocationValidationStatus.ShouldBe(LocationValidationStatus.OutsideGeofence.ToString());
        captured.ShouldNotBeNull();
        captured.LocationValidationStatus.ShouldBe(LocationValidationStatus.OutsideGeofence);
        captured.CheckInIp.ShouldBe("203.113.1.2");
    }

    [Test]
    public async Task OvernightShifts_ValidationMetricsAndEodAlertSkip_ShouldWorkAcrossMidnight()
    {
        // 1. WorkShiftService validation allows EndTime < StartTime with midnight-spanning break
        var uowMock = new Mock<IUnitOfWork>();
        var shiftRepoMock = new Mock<IWorkShiftRepository>();
        var mapperMock = new Mock<IMapper>();
        uowMock.Setup(u => u.WorkShifts).Returns(shiftRepoMock.Object);
        uowMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<WorkShiftDto>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<WorkShiftDto>>, CancellationToken>((op, ct) => op(ct));
        shiftRepoMock.Setup(r => r.GetByCodeAsync("NIGHT-01", default)).ReturnsAsync((WorkShift?)null);
        mapperMock.Setup(m => m.Map<WorkShiftDto>(It.IsAny<WorkShift>()))
            .Returns((WorkShift w) => new WorkShiftDto { Id = w.Id, Code = w.Code, IsOvernight = w.IsOvernight, StartTime = w.StartTime, EndTime = w.EndTime });

        var shiftService = new WorkShiftService(uowMock.Object, mapperMock.Object);
        var created = await shiftService.CreateShiftAsync(new CreateWorkShiftDto
        {
            Code = "NIGHT-01",
            Name = "Night Operations",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            BreakStart = new TimeOnly(2, 0),
            BreakEnd = new TimeOnly(2, 30),
            GracePeriodMinutes = 15,
            IsOvernight = true
        });
        created.IsOvernight.ShouldBeTrue();

        await Should.ThrowAsync<ArgumentException>(async () =>
            await shiftService.CreateShiftAsync(new CreateWorkShiftDto
            {
                Code = "INVALID-NIGHT",
                Name = "Invalid",
                StartTime = new TimeOnly(8, 0),
                EndTime = new TimeOnly(17, 0),
                IsOvernight = true
            }));

        // 2. Overnight metrics across midnight
        var nightShift = new WorkShift
        {
            Id = 9,
            Code = "NIGHT-01",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            BreakStart = new TimeOnly(2, 0),
            BreakEnd = new TimeOnly(2, 30),
            GracePeriodMinutes = 15,
            IsOvernight = true
        };

        var (onTimeStatus, onTimeLate) = AttendanceService.EvaluateArrival(new TimeOnly(22, 10), nightShift);
        onTimeStatus.ShouldBe(AttendanceStatus.Present);
        onTimeLate.ShouldBe(0);

        var (lateAfterMidnightStatus, lateAfterMidnightMinutes) = AttendanceService.EvaluateArrival(new TimeOnly(0, 15), nightShift);
        lateAfterMidnightStatus.ShouldBe(AttendanceStatus.Late);
        lateAfterMidnightMinutes.ShouldBe(135);

        var arrDay1 = new DateTime(2026, 12, 5, 22, 0, 0);
        var depDay2Early = new DateTime(2026, 12, 6, 5, 30, 0);
        var depDay2Full = new DateTime(2026, 12, 6, 6, 0, 0);

        AttendanceService.EvaluateEarlyLeave(arrDay1, depDay2Early, nightShift).ShouldBe(30);
        AttendanceService.CalculateNetWorkingHours(arrDay1, depDay2Early, nightShift).ShouldBe(7.00m);
        AttendanceService.EvaluateEarlyLeave(arrDay1, depDay2Full, nightShift).ShouldBe(0);
        AttendanceService.CalculateNetWorkingHours(arrDay1, depDay2Full, nightShift).ShouldBe(7.50m);

        // 3. AttendanceRecurringJobs skips ForgotCheckOut alert for IsOvernight shifts
        var attSvcMock = new Mock<IAttendanceService>();
        var jobUowMock = new Mock<IUnitOfWork>();
        var attRepoMock = new Mock<IAttendanceRepository>();
        var notifRepoMock = new Mock<INotificationRepository>();
        var notifSvcMock = new Mock<INotificationService>();
        var targetDate = new DateOnly(2026, 12, 5);

        jobUowMock.Setup(u => u.AttendanceRecords).Returns(attRepoMock.Object);
        jobUowMock.Setup(u => u.Notifications).Returns(notifRepoMock.Object);
        attSvcMock.Setup(s => s.ProcessDailyAbsencesAsync(targetDate, default))
            .ReturnsAsync(new AbsenceEvaluationResultDto { Date = targetDate });
        attRepoMock.Setup(r => r.GetUncheckedOutRecordsForDateAsync(targetDate, default)).ReturnsAsync(
        [
            new AttendanceRecord
            {
                Id = 51,
                EmployeeId = 1,
                WorkShift = nightShift,
                ArrivalTime = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue)).StartUtc.AddHours(22),
                Employee = new Developer { Id = 1, UserId = "night-user" }
            },
            new AttendanceRecord
            {
                Id = 52,
                EmployeeId = 2,
                WorkShift = new WorkShift { Id = 1, IsOvernight = false },
                ArrivalTime = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue)).StartUtc.AddHours(8),
                Employee = new Developer { Id = 2, UserId = "day-user" }
            }
        ]);

        var job = new AttendanceRecurringJobs(
            attSvcMock.Object,
            jobUowMock.Object,
            notifSvcMock.Object,
            new Mock<ILogger<AttendanceRecurringJobs>>().Object);

        var summary = await job.RunDailyEndOfDayProcessingAsync(targetDate);
        summary.ForgotCheckOutAlertCount.ShouldBe(1);
        notifSvcMock.Verify(n => n.NotifyUserAsync("night-user", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int?>(), default), Times.Never);
        notifSvcMock.Verify(n => n.NotifyUserAsync("day-user", It.IsAny<string>(), It.IsAny<string>(), "ForgotCheckOut", "AttendanceRecord", 52, default), Times.Once);
    }

    [Test]
    public async Task AttendanceService_UpdateAttendanceAsync_ShouldRecalculateMetricsAndAppendAuditReason()
    {
        var uowMock = new Mock<IUnitOfWork>();
        var attRepoMock = new Mock<IAttendanceRepository>();
        var empRepoMock = new Mock<IEmployeeRepository>();
        var otRepoMock = new Mock<IOvertimeRepository>();
        var mapperMock = new Mock<IMapper>();

        uowMock.Setup(u => u.AttendanceRecords).Returns(attRepoMock.Object);
        uowMock.Setup(u => u.Employees).Returns(empRepoMock.Object);
        uowMock.Setup(u => u.Overtime).Returns(otRepoMock.Object);
        uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);

        var shift = new WorkShift
        {
            Id = 1,
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0),
            GracePeriodMinutes = 15
        };

        var dayStartUtc = TimeZoneHelper.GetDayRangeUtcInVietnam(new DateTime(2026, 12, 3)).StartUtc;
        var existingRecord = new AttendanceRecord
        {
            Id = 88,
            EmployeeId = 10,
            WorkShiftId = 1,
            WorkShift = shift,
            ArrivalTime = dayStartUtc.AddHours(9).AddMinutes(15), // Late previously
            Status = AttendanceStatus.Late,
            LateMinutes = 45,
            Employee = new Developer { Id = 10, FirstName = "An", LastName = "Nguyen" }
        };

        attRepoMock.Setup(r => r.GetByIdWithDetailsAsync(88, true, default)).ReturnsAsync(existingRecord);
        attRepoMock.Setup(r => r.GetByIdWithDetailsAsync(88, false, default)).ReturnsAsync(existingRecord);
        otRepoMock.Setup(r => r.GetApprovedOvertimeForDateAsync(10, new DateOnly(2026, 12, 3), true, default))
            .ReturnsAsync((OvertimeRequest?)null);

        mapperMock.Setup(m => m.Map<AttendanceRecordDto>(It.IsAny<AttendanceRecord>()))
            .Returns((AttendanceRecord rec) => new AttendanceRecordDto
            {
                Id = rec.Id,
                EmployeeId = rec.EmployeeId,
                Status = rec.Status.ToString(),
                LateMinutes = rec.LateMinutes,
                EarlyLeaveMinutes = rec.EarlyLeaveMinutes,
                WorkingHours = rec.WorkingHours,
                Notes = rec.Notes
            });

        var service = new AttendanceService(uowMock.Object, mapperMock.Object, new Mock<ILogger<AttendanceService>>().Object);

        var updated = await service.UpdateAttendanceAsync(88, new UpdateAttendanceDto
        {
            ArrivalTime = dayStartUtc.AddHours(8).AddMinutes(30),
            DepartureTime = dayStartUtc.AddHours(17).AddMinutes(30),
            RecalculateMetrics = true,
            AuditReason = "HR corrected punch time"
        });

        updated.ShouldNotBeNull();
        updated.Status.ShouldBe(AttendanceStatus.Present.ToString());
        updated.LateMinutes.ShouldBe(0);
        updated.EarlyLeaveMinutes.ShouldBe(0);
        updated.WorkingHours.ShouldBe(8.00m);
        updated.Notes.ShouldNotBeNull();
        updated.Notes.ShouldContain("HR corrected punch time");
    }

    [Test]
    public async Task AttendanceCorrectionService_Workflow_ShouldValidateCreateApproveRejectCancelAndScope()
    {
        var uowMock = new Mock<IUnitOfWork>();
        var empRepoMock = new Mock<IEmployeeRepository>();
        var corrRepoMock = new Mock<IAttendanceCorrectionRepository>();
        var attRepoMock = new Mock<IAttendanceRepository>();
        var schedRepoMock = new Mock<IEmployeeScheduleRepository>();
        var shiftRepoMock = new Mock<IWorkShiftRepository>();
        var otRepoMock = new Mock<IOvertimeRepository>();
        var notifMock = new Mock<INotificationService>();
        var mapperMock = new Mock<IMapper>();

        uowMock.Setup(u => u.Employees).Returns(empRepoMock.Object);
        uowMock.Setup(u => u.AttendanceCorrections).Returns(corrRepoMock.Object);
        uowMock.Setup(u => u.AttendanceRecords).Returns(attRepoMock.Object);
        uowMock.Setup(u => u.EmployeeSchedules).Returns(schedRepoMock.Object);
        uowMock.Setup(u => u.WorkShifts).Returns(shiftRepoMock.Object);
        uowMock.Setup(u => u.Overtime).Returns(otRepoMock.Object);
        uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        uowMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<int>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<int>>, CancellationToken>((op, ct) => op(ct));

        mapperMock.Setup(m => m.Map<AttendanceCorrectionRequestDto>(It.IsAny<AttendanceCorrectionRequest>()))
            .Returns((AttendanceCorrectionRequest r) => new AttendanceCorrectionRequestDto
            {
                Id = r.Id,
                EmployeeId = r.EmployeeId,
                TargetDate = r.TargetDate,
                CorrectionType = r.CorrectionType.ToString(),
                Status = r.Status.ToString(),
                ApproverNotes = r.ApproverNotes
            });

        var emp = new Developer { Id = 12, UserId = "u-12", DepartmentId = 2, DirectManagerId = 3, IsActive = true };
        empRepoMock.Setup(r => r.GetByIdAsync(12, default)).ReturnsAsync(emp);

        var service = new AttendanceCorrectionService(uowMock.Object, mapperMock.Object, notificationService: notifMock.Object);

        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        await Should.ThrowAsync<ArgumentException>(async () =>
            await service.CreateRequestAsync(12, new CreateAttendanceCorrectionDto
            {
                TargetDate = vnToday.AddDays(1),
                CorrectionType = CorrectionType.MissingRecord,
                Reason = "Future correction"
            }));

        var pastDate = vnToday.AddDays(-2);
        var dayStartUtc = TimeZoneHelper.GetDayRangeUtcInVietnam(pastDate.ToDateTime(TimeOnly.MinValue)).StartUtc;
        corrRepoMock.Setup(r => r.HasPendingForDateAsync(12, pastDate, default)).ReturnsAsync(false);
        attRepoMock.Setup(r => r.GetRecordsForPeriodAsync(pastDate, pastDate, null, 12, default))
            .ReturnsAsync(Array.Empty<AttendanceRecord>());

        var createdDto = await service.CreateRequestAsync(12, new CreateAttendanceCorrectionDto
        {
            TargetDate = pastDate,
            CorrectionType = CorrectionType.MissingRecord,
            RequestedArrivalTime = dayStartUtc.AddHours(8).AddMinutes(30),
            RequestedDepartureTime = dayStartUtc.AddHours(17).AddMinutes(30),
            Reason = "Quên chấm vân tay"
        });
        createdDto.Status.ShouldBe(RequestStatus.Pending.ToString());

        // Scoped Manager from another department is forbidden
        var pendingEntity = new AttendanceCorrectionRequest
        {
            Id = 300,
            EmployeeId = 12,
            Employee = emp,
            TargetDate = pastDate,
            CorrectionType = CorrectionType.MissingRecord,
            RequestedArrivalTime = dayStartUtc.AddHours(8).AddMinutes(30),
            RequestedDepartureTime = dayStartUtc.AddHours(17).AddMinutes(30),
            Reason = "Quên chấm vân tay",
            Status = RequestStatus.Pending
        };
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(300, true, default)).ReturnsAsync(pendingEntity);
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(300, false, default)).ReturnsAsync(pendingEntity);

        await Should.ThrowAsync<ForbiddenAccessException>(async () =>
            await service.ApproveRequestAsync(
                300,
                approverEmployeeId: 99,
                isDirectorOrAdmin: false,
                approverScope: AccessScope.ManagerScoped(99, departmentId: 99)));

        // Valid manager in department approves -> creates AttendanceRecord & notifies employee
        var shift = new WorkShift
        {
            Id = 1,
            StartTime = new TimeOnly(8, 30),
            EndTime = new TimeOnly(17, 30),
            BreakStart = new TimeOnly(12, 0),
            BreakEnd = new TimeOnly(13, 0),
            GracePeriodMinutes = 15
        };
        shiftRepoMock.Setup(r => r.GetDefaultShiftAsync(default)).ReturnsAsync(shift);
        otRepoMock.Setup(r => r.GetApprovedOvertimeForDateAsync(12, pastDate, true, default)).ReturnsAsync((OvertimeRequest?)null);

        AttendanceRecord? createdAttendance = null;
        attRepoMock.Setup(r => r.AddAsync(It.IsAny<AttendanceRecord>(), default))
            .Callback<AttendanceRecord, CancellationToken>((rec, _) =>
            {
                rec.Id = 777;
                createdAttendance = rec;
            })
            .Returns(Task.CompletedTask);

        var approvedDto = await service.ApproveRequestAsync(
            300,
            approverEmployeeId: 3,
            isDirectorOrAdmin: false,
            dto: new ReviewRequestDto { Notes = "Đã xác nhận" },
            approverScope: AccessScope.ManagerScoped(3, departmentId: 2));

        approvedDto.Status.ShouldBe(RequestStatus.Approved.ToString());
        createdAttendance.ShouldNotBeNull();
        createdAttendance.WorkingHours.ShouldBe(8.00m);
        createdAttendance.Status.ShouldBe(AttendanceStatus.Present);
        notifMock.Verify(n => n.NotifyUserAsync("u-12", It.IsAny<string>(), It.IsAny<string>(), "CorrectionApproved", "AttendanceCorrectionRequest", 300, default), Times.Once);

        // Reject and Cancel flows
        var rejectTarget = new AttendanceCorrectionRequest
        {
            Id = 301,
            EmployeeId = 12,
            Employee = emp,
            TargetDate = pastDate.AddDays(-1),
            CorrectionType = CorrectionType.ForgotCheckIn,
            Reason = "Forgot",
            Status = RequestStatus.Pending
        };
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(301, true, default)).ReturnsAsync(rejectTarget);
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(301, false, default)).ReturnsAsync(rejectTarget);
        var rejectedDto = await service.RejectRequestAsync(301, 3, isDirectorOrAdmin: false, new ReviewRequestDto { Notes = "Không hợp lệ" });
        rejectedDto.Status.ShouldBe(RequestStatus.Rejected.ToString());

        var cancelTarget = new AttendanceCorrectionRequest
        {
            Id = 302,
            EmployeeId = 12,
            Employee = emp,
            TargetDate = pastDate.AddDays(-2),
            CorrectionType = CorrectionType.WrongTime,
            Reason = "Wrong time",
            Status = RequestStatus.Pending
        };
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(302, true, default)).ReturnsAsync(cancelTarget);
        corrRepoMock.Setup(r => r.GetByIdWithDetailsAsync(302, false, default)).ReturnsAsync(cancelTarget);
        var cancelledDto = await service.CancelRequestAsync(302, callerEmployeeId: 12, isPrivilegedAdmin: false);
        cancelledDto.Status.ShouldBe(RequestStatus.Cancelled.ToString());
    }

    [Test]
    public async Task LeaveService_HalfDayApprovedCancelRefundAndRollover_ShouldWorkCorrectly()
    {
        var uowMock = new Mock<IUnitOfWork>();
        var empRepoMock = new Mock<IEmployeeRepository>();
        var leaveRepoMock = new Mock<ILeaveRepository>();
        var holidayRepoMock = new Mock<IHolidayRepository>();
        var notifMock = new Mock<INotificationService>();
        var mapperMock = new Mock<IMapper>();

        uowMock.Setup(u => u.Employees).Returns(empRepoMock.Object);
        uowMock.Setup(u => u.Leave).Returns(leaveRepoMock.Object);
        uowMock.Setup(u => u.Holidays).Returns(holidayRepoMock.Object);
        uowMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        uowMock.Setup(u => u.ExecuteInTransactionAsync(It.IsAny<Func<CancellationToken, Task<int>>>(), It.IsAny<CancellationToken>()))
            .Returns<Func<CancellationToken, Task<int>>, CancellationToken>((op, ct) => op(ct));

        holidayRepoMock.Setup(r => r.GetHolidayDatesInRangeAsync(It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);

        mapperMock.Setup(m => m.Map<LeaveRequestDto>(It.IsAny<LeaveRequest>()))
            .Returns((LeaveRequest r) => new LeaveRequestDto
            {
                Id = r.Id,
                EmployeeId = r.EmployeeId,
                LeaveTypeId = r.LeaveTypeId,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                Session = r.Session.ToString(),
                TotalDays = r.TotalDays,
                Status = r.Status.ToString()
            });

        var emp = new Developer { Id = 5, UserId = "emp-5", IsActive = true };
        var annualType = new LeaveType { Id = 1, Code = "ANNUAL", Name = "Annual Leave", DefaultDaysPerYear = 12, RequiresBalance = true, IsActive = true };
        var sickType = new LeaveType { Id = 2, Code = "SICK", Name = "Sick Leave", DefaultDaysPerYear = 30, RequiresBalance = true, IsActive = true };

        empRepoMock.Setup(r => r.GetByIdAsync(5, default)).ReturnsAsync(emp);
        leaveRepoMock.Setup(r => r.GetLeaveTypeByIdAsync(1, default)).ReturnsAsync(annualType);

        var service = new LeaveService(uowMock.Object, mapperMock.Object, notificationService: notifMock.Object);

        // 1. Half-day Morning & Afternoon non-overlapping
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        var futureWeekday = vnToday.AddDays(10);
        while (futureWeekday.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            futureWeekday = futureWeekday.AddDays(1);
        }

        // Half-day spanning multiple days is rejected
        await Should.ThrowAsync<ArgumentException>(async () =>
            await service.CreateRequestAsync(5, new CreateLeaveRequestDto
            {
                LeaveTypeId = 1,
                StartDate = futureWeekday,
                EndDate = futureWeekday.AddDays(1),
                Session = LeaveSession.Morning,
                Reason = "Invalid half day"
            }));

        leaveRepoMock.Setup(r => r.HasOverlappingSessionRequestAsync(5, futureWeekday, futureWeekday, LeaveSession.Afternoon, null, default))
            .ReturnsAsync(false);
        leaveRepoMock.Setup(r => r.GetBalanceAsync(5, 1, futureWeekday.Year, false, default))
            .ReturnsAsync(new LeaveBalance { EmployeeId = 5, LeaveTypeId = 1, Year = futureWeekday.Year, EntitledDays = 12m, UsedDays = 0m });

        var halfDayDto = await service.CreateRequestAsync(5, new CreateLeaveRequestDto
        {
            LeaveTypeId = 1,
            StartDate = futureWeekday,
            EndDate = futureWeekday,
            Session = LeaveSession.Afternoon,
            Reason = "Việc gia đình buổi chiều"
        });
        halfDayDto.TotalDays.ShouldBe(0.5m);
        halfDayDto.Session.ShouldBe(LeaveSession.Afternoon.ToString());

        // 2. Cancelling future Approved request by employee refunds UsedDays
        var balance = new LeaveBalance
        {
            EmployeeId = 5,
            LeaveTypeId = 1,
            Year = futureWeekday.Year,
            EntitledDays = 12m,
            CarriedOverDays = 2m,
            UsedDays = 5m
        };
        var approvedFutureLeave = new LeaveRequest
        {
            Id = 500,
            EmployeeId = 5,
            Employee = emp,
            LeaveTypeId = 1,
            LeaveType = annualType,
            StartDate = futureWeekday,
            EndDate = futureWeekday,
            Session = LeaveSession.FullDay,
            TotalDays = 1m,
            Status = RequestStatus.Approved
        };

        leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(500, true, default)).ReturnsAsync(approvedFutureLeave);
        leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(500, false, default)).ReturnsAsync(approvedFutureLeave);
        leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, futureWeekday.Year, default)).ReturnsAsync(balance);

        var cancelledLeave = await service.CancelRequestAsync(500, callerEmployeeId: 5, isPrivilegedAdmin: false);
        cancelledLeave.Status.ShouldBe(RequestStatus.Cancelled.ToString());
        balance.UsedDays.ShouldBe(4m);
        balance.RemainingDays.ShouldBe(10m); // 12 + 2 - 4

        // Admin/HR revoking another employee's Approved leave notifies them
        var pastApprovedLeave = new LeaveRequest
        {
            Id = 501,
            EmployeeId = 5,
            Employee = emp,
            LeaveTypeId = 1,
            LeaveType = annualType,
            StartDate = vnToday.AddDays(-1),
            EndDate = vnToday.AddDays(-1),
            Session = LeaveSession.Morning,
            TotalDays = 0.5m,
            Status = RequestStatus.Approved
        };
        leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(501, true, default)).ReturnsAsync(pastApprovedLeave);
        leaveRepoMock.Setup(r => r.GetRequestByIdWithDetailsAsync(501, false, default)).ReturnsAsync(pastApprovedLeave);
        leaveRepoMock.Setup(r => r.GetBalanceForUpdateAsync(5, 1, vnToday.AddDays(-1).Year, default)).ReturnsAsync(balance);

        await service.CancelRequestAsync(501, callerEmployeeId: 1, isPrivilegedAdmin: true);
        balance.UsedDays.ShouldBe(3.5m);
        notifMock.Verify(n => n.NotifyUserAsync("emp-5", It.IsAny<string>(), It.IsAny<string>(), "LeaveCancelled", "LeaveRequest", 501, default), Times.Once);

        // 3. Annual Leave Rollover Job caps ANNUAL carryover at maxCarryOverDays, zeroes SICK carryover, and is idempotent
        var targetYear = 2027;
        leaveRepoMock.Setup(r => r.GetAllLeaveTypesAsync(false, default)).ReturnsAsync([annualType, sickType]);
        empRepoMock.Setup(r => r.FindAsync(It.IsAny<System.Linq.Expressions.Expression<Func<Employee, bool>>>(), false, default))
            .ReturnsAsync([emp]);
        leaveRepoMock.Setup(r => r.GetBalancesByYearAsync(2026, false, default)).ReturnsAsync(
        [
            new LeaveBalance { EmployeeId = 5, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 4m }, // Remaining 8 => capped 5
            new LeaveBalance { EmployeeId = 5, LeaveTypeId = 2, Year = 2026, EntitledDays = 30m, UsedDays = 5m }  // Sick: Remaining 25 => 0 carryOver
        ]);

        var createdTargets = new List<LeaveBalance>();
        leaveRepoMock.Setup(r => r.GetBalancesByYearAsync(targetYear, true, default))
            .ReturnsAsync(() => createdTargets);
        leaveRepoMock.Setup(r => r.AddBalanceAsync(It.IsAny<LeaveBalance>(), default))
            .Callback<LeaveBalance, CancellationToken>((b, _) => createdTargets.Add(b))
            .Returns(Task.CompletedTask);

        var job = new LeaveRolloverJob(service, new Mock<ILogger<LeaveRolloverJob>>().Object);
        var rollover1 = await job.RunAnnualLeaveRolloverAsync(targetYear, maxCarryOverDays: 5m);

        rollover1.EmployeesProcessed.ShouldBe(1);
        rollover1.BalancesCreated.ShouldBe(2);
        rollover1.TotalCarriedOverDays.ShouldBe(5m);
        createdTargets.First(b => b.LeaveTypeId == 1).CarriedOverDays.ShouldBe(5m);
        createdTargets.First(b => b.LeaveTypeId == 1).RemainingDays.ShouldBe(17m); // 12 + 5
        createdTargets.First(b => b.LeaveTypeId == 2).CarriedOverDays.ShouldBe(0m);

        // Second execution in same year does not duplicate CarriedOverDays
        var rollover2 = await job.RunAnnualLeaveRolloverAsync(targetYear, maxCarryOverDays: 5m);
        rollover2.BalancesCreated.ShouldBe(0);
        rollover2.BalancesUpdated.ShouldBe(0);
        createdTargets.First(b => b.LeaveTypeId == 1).CarriedOverDays.ShouldBe(5m);
    }
}
