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
}
