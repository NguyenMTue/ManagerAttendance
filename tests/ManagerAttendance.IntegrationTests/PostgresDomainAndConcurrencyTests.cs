using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.IntegrationTests;

[TestFixture]
public class PostgresDomainAndConcurrencyTests
{
    [Test]
    public async Task TphAndUtcDateTime_CreatingDeveloperAndQaShouldPersistDiscriminatorAndUtcKindInPostgres()
    {
        var (adminClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("admin@attendance.com", "Admin123!");
        using var _ = adminClient;

        var unique = Guid.NewGuid().ToString("N")[..8];
        var devEmail = $"it.dev.{unique}@attendance.com";
        var qaEmail = $"it.qa.{unique}@attendance.com";

        var devRes = await adminClient.PostAsJsonAsync("/api/employee/developer", new CreateDeveloperDto
        {
            FirstName = "Integration",
            LastName = "Developer",
            Email = devEmail,
            Department = DepartmentType.Development,
            Band = BandType.Senior,
            TechnicalDirection = "Distributed Systems",
            CodingSkillsFlag = "C#, PostgreSQL, Redis"
        }, IntegrationTestFixture.JsonOptions);

        devRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var devPayload = await devRes.Content.ReadFromJsonAsync<ApiResponse<EmployeeDto>>(IntegrationTestFixture.JsonOptions);
        devPayload.ShouldNotBeNull();
        devPayload.Data.ShouldNotBeNull();
        devPayload.Data.EmployeeType.ShouldBe("Developer");

        var qaRes = await adminClient.PostAsJsonAsync("/api/employee/qa", new CreateQADto
        {
            FirstName = "Integration",
            LastName = "QA",
            Email = qaEmail,
            Department = DepartmentType.QA,
            Band = BandType.Mid,
            TestingMethodology = "Contract & E2E",
            AutomationSkills = true
        }, IntegrationTestFixture.JsonOptions);

        qaRes.StatusCode.ShouldBe(HttpStatusCode.Created);

        using var scope = IntegrationTestFixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var persistedDev = await db.Employees.OfType<Developer>().AsNoTracking().FirstOrDefaultAsync(d => d.Email == devEmail);
        persistedDev.ShouldNotBeNull();
        persistedDev.TechnicalDirection.ShouldBe("Distributed Systems");
        persistedDev.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);

        var persistedQa = await db.Employees.OfType<QA>().AsNoTracking().FirstOrDefaultAsync(q => q.Email == qaEmail);
        persistedQa.ShouldNotBeNull();
        persistedQa.TestingMethodology.ShouldBe("Contract & E2E");
        persistedQa.AutomationSkills.ShouldBeTrue();
        persistedQa.CreatedAt.Kind.ShouldBe(DateTimeKind.Utc);
    }

    [Test]
    public async Task LeaveConcurrentApproval_ShouldDeductBalanceOnceAndWriteJsonbAuditLogInPostgres()
    {
        var (empClient, empAuth) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("dev.frontend@attendance.com", "Employee123!");
        var (managerClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("manager.it@attendance.com", "Manager123!");
        var (directorClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("director@attendance.com", "Director123!");
        using var _1 = empClient;
        using var _2 = managerClient;
        using var _3 = directorClient;

        int employeeId = empAuth.EmployeeId!.Value;
        int annualLeaveTypeId;
        DateOnly leaveDate;
        decimal initialUsedDays;

        using (var scope = IntegrationTestFixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var annualType = await db.LeaveTypes.AsNoTracking().FirstAsync(lt => lt.Code == "ANNUAL");
            annualLeaveTypeId = annualType.Id;

            var year = TimeZoneHelper.CurrentVietnamTime.Year;
            var holidays = await db.Holidays.AsNoTracking()
                .Where(h => h.Date.Year == year || h.IsRecurringAnnually)
                .ToListAsync();

            // Pick a guaranteed weekday in November/October that does not hit a holiday or existing leave request
            leaveDate = new DateOnly(year, 11, 18);
            while (leaveDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
                   holidays.Any(h => h.Date == leaveDate || (h.IsRecurringAnnually && h.Date.Month == leaveDate.Month && h.Date.Day == leaveDate.Day)))
            {
                leaveDate = leaveDate.AddDays(1);
            }

            var balance = await db.LeaveBalances.AsNoTracking()
                .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == annualLeaveTypeId && b.Year == year);
            initialUsedDays = balance?.UsedDays ?? 0m;
        }

        // Employee submits a 1-day annual leave request
        var submitRes = await empClient.PostAsJsonAsync("/api/leave/requests", new CreateLeaveRequestDto
        {
            LeaveTypeId = annualLeaveTypeId,
            StartDate = leaveDate,
            EndDate = leaveDate,
            Reason = "Integration concurrency test leave"
        }, IntegrationTestFixture.JsonOptions);

        submitRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var submitPayload = await submitRes.Content.ReadFromJsonAsync<ApiResponse<LeaveRequestDto>>(IntegrationTestFixture.JsonOptions);
        submitPayload.ShouldNotBeNull();
        submitPayload.Data.ShouldNotBeNull();
        var requestId = submitPayload.Data.Id;
        submitPayload.Data.TotalDays.ShouldBe(1m);

        // Two reviewers attempt concurrent approval on the same pending leave request
        var approveTask1 = managerClient.PutAsJsonAsync($"/api/leave/requests/{requestId}/approve", new ReviewRequestDto { Notes = "Manager approve" }, IntegrationTestFixture.JsonOptions);
        var approveTask2 = directorClient.PutAsJsonAsync($"/api/leave/requests/{requestId}/approve", new ReviewRequestDto { Notes = "Director approve" }, IntegrationTestFixture.JsonOptions);

        var responses = await Task.WhenAll(approveTask1, approveTask2);
        var successCount = responses.Count(r => r.StatusCode == HttpStatusCode.OK);
        var rejectedCount = responses.Count(r => !r.IsSuccessStatusCode);

        successCount.ShouldBe(1, $"Expected exactly one concurrent approval to succeed, got statuses: {responses[0].StatusCode}, {responses[1].StatusCode}");
        rejectedCount.ShouldBe(1);

        // Verify PostgreSQL state: balance deducted exactly once, request status is Approved, and AuditLog jsonb entry exists
        using var verifyScope = IntegrationTestFixture.Factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var persistedRequest = await verifyDb.LeaveRequests.AsNoTracking().FirstAsync(r => r.Id == requestId);
        persistedRequest.Status.ShouldBe(RequestStatus.Approved);

        var updatedBalance = await verifyDb.LeaveBalances.AsNoTracking()
            .FirstAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == annualLeaveTypeId && b.Year == leaveDate.Year);
        updatedBalance.UsedDays.ShouldBe(initialUsedDays + 1m);

        var entityIdStr = requestId.ToString();
        var auditEntry = await verifyDb.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == nameof(LeaveRequest) && a.EntityId == entityIdStr && a.Action == "Approve")
            .OrderByDescending(a => a.Id)
            .FirstOrDefaultAsync();

        auditEntry.ShouldNotBeNull();
        auditEntry.NewValues.ShouldNotBeNullOrWhiteSpace();
        using var jsonDoc = JsonDocument.Parse(auditEntry.NewValues);
        jsonDoc.RootElement.ValueKind.ShouldBe(JsonValueKind.Object);
    }

    [Test]
    public async Task Phase8_OfficeLocation_OvernightShift_CorrectionAndHalfDayLeaveRefund_ShouldPersistAndAuditInPostgres()
    {
        var (adminClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("admin@attendance.com", "Admin123!");
        var (empClient, empAuth) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("dev.frontend@attendance.com", "Employee123!");
        var (managerClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("manager.it@attendance.com", "Manager123!");
        using var _1 = adminClient;
        using var _2 = empClient;
        using var _3 = managerClient;

        var unique = Guid.NewGuid().ToString("N")[..8];

        // 1. Create OfficeLocation and Overnight WorkShift
        var locRes = await adminClient.PostAsJsonAsync("/api/office-locations", new CreateOfficeLocationDto
        {
            Name = $"Branch Office {unique}",
            Address = "District 1, HCMC",
            Latitude = 10.7721,
            Longitude = 106.6983,
            AllowedRadiusMeters = 250,
            AllowedIpCidrs = "10.10.0.0/16"
        }, IntegrationTestFixture.JsonOptions);
        locRes.StatusCode.ShouldBe(HttpStatusCode.Created);

        var shiftRes = await adminClient.PostAsJsonAsync("/api/workshifts", new CreateWorkShiftDto
        {
            Code = $"NGH-{unique[..5]}".ToUpperInvariant(),
            Name = $"Overnight Support {unique}",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            BreakStart = new TimeOnly(2, 0),
            BreakEnd = new TimeOnly(2, 30),
            GracePeriodMinutes = 15,
            IsOvernight = true,
            IsDefault = false
        }, IntegrationTestFixture.JsonOptions);
        shiftRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var shiftPayload = await shiftRes.Content.ReadFromJsonAsync<ApiResponse<WorkShiftDto>>(IntegrationTestFixture.JsonOptions);
        shiftPayload.ShouldNotBeNull();
        shiftPayload.Data.ShouldNotBeNull();
        shiftPayload.Data!.IsOvernight.ShouldBeTrue();

        // 2. Employee submits MissingRecord attendance correction for a past day and Manager approves it
        var vnToday = DateOnly.FromDateTime(TimeZoneHelper.CurrentVietnamTime);
        var corrTargetDate = vnToday.AddDays(-5);
        while (corrTargetDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            corrTargetDate = corrTargetDate.AddDays(-1);
        }

        var dayStartUtc = TimeZoneHelper.GetDayRangeUtcInVietnam(corrTargetDate.ToDateTime(TimeOnly.MinValue)).StartUtc;
        var corrRes = await empClient.PostAsJsonAsync("/api/attendance-corrections", new CreateAttendanceCorrectionDto
        {
            TargetDate = corrTargetDate,
            CorrectionType = CorrectionType.MissingRecord,
            RequestedArrivalTime = dayStartUtc.AddHours(8).AddMinutes(30),
            RequestedDepartureTime = dayStartUtc.AddHours(17).AddMinutes(30),
            Reason = $"Integration test correction {unique}"
        }, IntegrationTestFixture.JsonOptions);
        corrRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var corrPayload = await corrRes.Content.ReadFromJsonAsync<ApiResponse<AttendanceCorrectionRequestDto>>(IntegrationTestFixture.JsonOptions);
        corrPayload.ShouldNotBeNull();
        corrPayload.Data.ShouldNotBeNull();
        var corrId = corrPayload.Data!.Id;

        var approveCorrRes = await managerClient.PutAsJsonAsync(
            $"/api/attendance-corrections/{corrId}/approve",
            new ReviewRequestDto { Notes = "Approved by manager" },
            IntegrationTestFixture.JsonOptions);
        approveCorrRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var approveCorrPayload = await approveCorrRes.Content.ReadFromJsonAsync<ApiResponse<AttendanceCorrectionRequestDto>>(IntegrationTestFixture.JsonOptions);
        approveCorrPayload.ShouldNotBeNull();
        approveCorrPayload.Data.ShouldNotBeNull();
        approveCorrPayload.Data!.Status.ShouldBe("Approved");

        // 3. Employee submits Morning half-day leave (0.5) in the future, Manager approves, then employee cancels to refund UsedDays
        int employeeId = empAuth.EmployeeId!.Value;
        int annualTypeId;
        DateOnly futureDate = vnToday.AddDays(21);
        decimal beforeUsedDays;

        using (var scope = IntegrationTestFixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            annualTypeId = (await db.LeaveTypes.AsNoTracking().FirstAsync(lt => lt.Code == "ANNUAL")).Id;
            var holidays = await db.Holidays.AsNoTracking().Where(h => h.Date.Year == futureDate.Year || h.IsRecurringAnnually).ToListAsync();
            while (futureDate.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ||
                   holidays.Any(h => h.Date == futureDate || (h.IsRecurringAnnually && h.Date.Month == futureDate.Month && h.Date.Day == futureDate.Day)))
            {
                futureDate = futureDate.AddDays(1);
            }

            var balance = await db.LeaveBalances.AsNoTracking()
                .FirstOrDefaultAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == annualTypeId && b.Year == futureDate.Year);
            beforeUsedDays = balance?.UsedDays ?? 0m;
        }

        var leaveRes = await empClient.PostAsJsonAsync("/api/leave/requests", new CreateLeaveRequestDto
        {
            LeaveTypeId = annualTypeId,
            StartDate = futureDate,
            EndDate = futureDate,
            Session = LeaveSession.Morning,
            Reason = $"Half-day integration test {unique}"
        }, IntegrationTestFixture.JsonOptions);
        leaveRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var leavePayload = await leaveRes.Content.ReadFromJsonAsync<ApiResponse<LeaveRequestDto>>(IntegrationTestFixture.JsonOptions);
        leavePayload.ShouldNotBeNull();
        leavePayload.Data.ShouldNotBeNull();
        var leaveRequestId = leavePayload.Data!.Id;
        leavePayload.Data!.TotalDays.ShouldBe(0.5m);
        leavePayload.Data!.Session.ShouldBe("Morning");

        var approveLeaveRes = await managerClient.PutAsJsonAsync(
            $"/api/leave/requests/{leaveRequestId}/approve",
            new ReviewRequestDto { Notes = "Approved half-day" },
            IntegrationTestFixture.JsonOptions);
        approveLeaveRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        var cancelLeaveRes = await empClient.PutAsync($"/api/leave/requests/{leaveRequestId}/cancel", content: null);
        cancelLeaveRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var verifyScope = IntegrationTestFixture.Factory.Services.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var persistedCorrection = await verifyDb.AttendanceCorrectionRequests.AsNoTracking().FirstAsync(c => c.Id == corrId);
        persistedCorrection.Status.ShouldBe(RequestStatus.Approved);
        persistedCorrection.AttendanceRecordId.ShouldNotBeNull();

        var cancelledLeave = await verifyDb.LeaveRequests.AsNoTracking().FirstAsync(l => l.Id == leaveRequestId);
        cancelledLeave.Status.ShouldBe(RequestStatus.Cancelled);

        var refundedBalance = await verifyDb.LeaveBalances.AsNoTracking()
            .FirstAsync(b => b.EmployeeId == employeeId && b.LeaveTypeId == annualTypeId && b.Year == futureDate.Year);
        refundedBalance.UsedDays.ShouldBe(beforeUsedDays);
    }
}
