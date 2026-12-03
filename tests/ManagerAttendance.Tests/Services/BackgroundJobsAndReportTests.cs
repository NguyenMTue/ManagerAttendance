using System.Text;
using ManagerAttendance.BackgroundJobs;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using ManagerAttendance.Repositories;
using ManagerAttendance.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.Tests.Services;

[TestFixture]
public class BackgroundJobsAndReportTests
{
    private static ApplicationDbContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    [Test]
    public async Task AttendanceRecurringJobs_RunDailyEndOfDayProcessing_ShouldMarkAbsencesAndAlertForgotCheckOut()
    {
        var attendanceServiceMock = new Mock<IAttendanceService>();
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        var attendanceRepoMock = new Mock<IAttendanceRepository>();
        var notificationServiceMock = new Mock<INotificationService>();

        var targetDate = new DateOnly(2026, 12, 3);
        attendanceServiceMock
            .Setup(s => s.ProcessDailyAbsencesAsync(targetDate, default))
            .ReturnsAsync(new AbsenceEvaluationResultDto { Date = targetDate, MarkedAbsentCount = 2 });

        var uncheckedRecords = new List<AttendanceRecord>
        {
            new()
            {
                Id = 10,
                EmployeeId = 3,
                ArrivalTime = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue)).StartUtc.AddHours(8),
                Status = AttendanceStatus.Present,
                Employee = new Developer { Id = 3, UserId = "user-3", FirstName = "Minh", LastName = "Le" }
            },
            new()
            {
                Id = 11,
                EmployeeId = 4,
                ArrivalTime = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue)).StartUtc.AddHours(9),
                Status = AttendanceStatus.Late,
                Employee = new Developer { Id = 4, UserId = string.Empty, FirstName = "No", LastName = "User" }
            }
        };

        attendanceRepoMock
            .Setup(r => r.GetUncheckedOutRecordsForDateAsync(targetDate, default))
            .ReturnsAsync(uncheckedRecords);
        unitOfWorkMock.Setup(u => u.AttendanceRecords).Returns(attendanceRepoMock.Object);

        var job = new AttendanceRecurringJobs(
            attendanceServiceMock.Object,
            unitOfWorkMock.Object,
            notificationServiceMock.Object,
            new Mock<ILogger<AttendanceRecurringJobs>>().Object);

        var summary = await job.RunDailyEndOfDayProcessingAsync(targetDate);

        summary.Date.ShouldBe(targetDate);
        summary.AbsenceResult.MarkedAbsentCount.ShouldBe(2);
        summary.ForgotCheckOutAlertCount.ShouldBe(1);

        notificationServiceMock.Verify(
            n => n.NotifyUserAsync(
                "user-3",
                It.IsAny<string>(),
                It.IsAny<string>(),
                "ForgotCheckOut",
                "AttendanceRecord",
                10,
                default),
            Times.Once);
    }

    [Test]
    public async Task TokenCleanupJob_ShouldDeleteExpiredAndOldRevokedTokensWhileKeepingActiveOnes()
    {
        await using var context = CreateInMemoryContext();
        var now = DateTime.UtcNow;

        context.RefreshTokens.AddRange(
            new RefreshToken { UserId = "u1", Token = "active-token", ExpiresAt = now.AddDays(5), CreatedAt = now },
            new RefreshToken { UserId = "u2", Token = "expired-token", ExpiresAt = now.AddMinutes(-5), CreatedAt = now.AddDays(-2) },
            new RefreshToken { UserId = "u3", Token = "old-revoked-token", ExpiresAt = now.AddDays(3), RevokedAt = now.AddDays(-10), CreatedAt = now.AddDays(-12) },
            new RefreshToken { UserId = "u4", Token = "recent-revoked-token", ExpiresAt = now.AddDays(3), RevokedAt = now.AddDays(-1), CreatedAt = now.AddDays(-2) }
        );
        await context.SaveChangesAsync();

        var refreshRepo = new RefreshTokenRepository(context);
        var unitOfWorkMock = new Mock<IUnitOfWork>();
        unitOfWorkMock.Setup(u => u.RefreshTokens).Returns(refreshRepo);
        unitOfWorkMock.Setup(u => u.SaveChangesAsync(default)).Returns(() => context.SaveChangesAsync());

        var job = new TokenCleanupJob(unitOfWorkMock.Object, new Mock<ILogger<TokenCleanupJob>>().Object);
        var deleted = await job.CleanupExpiredRefreshTokensAsync();

        deleted.ShouldBe(2);
        var remainingTokens = await context.RefreshTokens.Select(t => t.Token).ToListAsync();
        remainingTokens.ShouldContain("active-token");
        remainingTokens.ShouldContain("recent-revoked-token");
        remainingTokens.ShouldNotContain("expired-token");
        remainingTokens.ShouldNotContain("old-revoked-token");
    }

    [Test]
    public async Task ReportService_KpiAndMonthlyExports_ShouldGenerateValidExcelCsvAndPdf()
    {
        await using var context = CreateInMemoryContext();

        var dept = new Department { Id = 1, Code = "ENG", Name = "Engineering", IsActive = true };
        var pos = new Position { Id = 1, Code = "DEV", Name = "Senior Developer", Level = 3 };
        var leaveType = new LeaveType { Id = 1, Code = "AL", Name = "Annual Leave", DefaultDaysPerYear = 12, RequiresBalance = true, IsActive = true };

        var emp1 = new Developer
        {
            Id = 1,
            UserId = "u1",
            EmployeeCode = "EMP-0001",
            FirstName = "An",
            LastName = "Nguyen",
            Email = "an@attendance.com",
            DepartmentId = 1,
            PositionId = 1,
            Department = DepartmentType.Development,
            IsActive = true,
            EmploymentStatus = EmploymentStatus.Active
        };

        var emp2 = new QA
        {
            Id = 2,
            UserId = "u2",
            EmployeeCode = "EMP-0002",
            FirstName = "Binh",
            LastName = "Tran",
            Email = "binh@attendance.com",
            DepartmentId = 1,
            PositionId = 1,
            Department = DepartmentType.QA,
            IsActive = true,
            EmploymentStatus = EmploymentStatus.Active
        };

        var targetDate = new DateOnly(2026, 12, 3);
        var dayStartUtc = TimeZoneHelper.GetDayRangeUtcInVietnam(targetDate.ToDateTime(TimeOnly.MinValue)).StartUtc;

        context.Departments.Add(dept);
        context.Positions.Add(pos);
        context.LeaveTypes.Add(leaveType);
        context.Employees.AddRange(emp1, emp2);
        context.LeaveBalances.Add(new LeaveBalance { Id = 1, EmployeeId = 1, LeaveTypeId = 1, Year = 2026, EntitledDays = 12m, UsedDays = 2m });
        context.AttendanceRecords.AddRange(
            new AttendanceRecord
            {
                Id = 1,
                EmployeeId = 1,
                ArrivalTime = dayStartUtc.AddHours(8).AddMinutes(15),
                DepartureTime = dayStartUtc.AddHours(17).AddMinutes(30),
                Status = AttendanceStatus.Present,
                WorkingHours = 8.25m,
                OvertimeHours = 1.5m
            },
            new AttendanceRecord
            {
                Id = 2,
                EmployeeId = 1,
                ArrivalTime = dayStartUtc.AddDays(-1).AddHours(9).AddMinutes(5),
                DepartureTime = dayStartUtc.AddDays(-1).AddHours(17).AddMinutes(30),
                Status = AttendanceStatus.Late,
                LateMinutes = 35,
                WorkingHours = 7.42m
            });
        context.LeaveRequests.Add(new LeaveRequest
        {
            Id = 1,
            EmployeeId = 2,
            LeaveTypeId = 1,
            StartDate = targetDate,
            EndDate = targetDate,
            TotalDays = 1m,
            Reason = "Rest",
            Status = RequestStatus.Approved
        });
        await context.SaveChangesAsync();

        var service = new ReportService(context);

        // 1. Organization KPI
        var orgKpi = await service.GetDashboardKpiAsync(targetDate, departmentId: null, callerEmployeeId: null, isManagement: true);
        orgKpi.Scope.ShouldBe("Organization");
        orgKpi.TotalActiveEmployees.ShouldBe(2);
        orgKpi.PresentToday.ShouldBe(1);
        orgKpi.OnLeaveToday.ShouldBe(1);
        orgKpi.NotCheckedInToday.ShouldBe(0);
        orgKpi.AttendanceRatePercent.ShouldBe(50.0m);

        // 2. Personal KPI
        var personalKpi = await service.GetDashboardKpiAsync(targetDate, departmentId: null, callerEmployeeId: 1, isManagement: false);
        personalKpi.Scope.ShouldBe("Personal");
        personalKpi.MyTodayStatus.ShouldBe("Present");
        personalKpi.MyPresentDaysThisMonth.ShouldBe(2);
        personalKpi.MyLateDaysThisMonth.ShouldBe(1);
        personalKpi.MyRemainingLeaveDays.ShouldBe(10m);

        // 3. Monthly Timesheet
        var report = await service.GetMonthlyTimesheetAsync(2026, 12);
        report.Rows.Count.ShouldBe(2);
        var anRow = report.Rows.First(r => r.EmployeeId == 1);
        anRow.PresentDays.ShouldBe(2);
        anRow.LateDays.ShouldBe(1);
        anRow.TotalLateMinutes.ShouldBe(35);
        anRow.TotalWorkingHours.ShouldBe(15.67m);
        anRow.TotalOvertimeHours.ShouldBe(1.5m);
        report.Rows.First(r => r.EmployeeId == 2).LeaveDays.ShouldBe(1);

        // 4. Streaming Excel (.xlsx -> ZIP header PK)
        var excelExport = await service.ExportMonthlyTimesheetExcelAsync(2026, 12);
        await using (excelExport.Content)
        {
            excelExport.ContentType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            excelExport.Content.Length.ShouldBeGreaterThan(100);
            var header = new byte[2];
            await excelExport.Content.ReadExactlyAsync(header, 0, 2);
            header.ShouldBe([(byte)'P', (byte)'K']);
        }

        // 5. Streaming CSV (UTF-8 BOM + data rows)
        var csvExport = await service.ExportMonthlyTimesheetCsvAsync(2026, 12);
        await using (csvExport.Content)
        {
            csvExport.ContentType.ShouldBe("text/csv; charset=utf-8");
            using var reader = new StreamReader(csvExport.Content, Encoding.UTF8);
            var csvText = await reader.ReadToEndAsync();
            csvText.ShouldContain("EmployeeCode,EmployeeName");
            csvText.ShouldContain("EMP-0001,An Nguyen");
            csvText.ShouldContain("15.67,1.5");
        }

        // 6. Streaming PDF (%PDF- header)
        var pdfExport = await service.ExportMonthlyTimesheetPdfAsync(2026, 12);
        await using (pdfExport.Content)
        {
            pdfExport.ContentType.ShouldBe("application/pdf");
            pdfExport.Content.Length.ShouldBeGreaterThan(500);
            var header = new byte[5];
            await pdfExport.Content.ReadExactlyAsync(header, 0, 5);
            Encoding.ASCII.GetString(header).ShouldBe("%PDF-");
        }
    }
}
