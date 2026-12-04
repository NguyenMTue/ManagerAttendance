using System.Net;
using System.Net.Http.Json;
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
public class AuthAndRbacIntegrationTests
{
    [Test]
    public async Task Register_ShouldEnforceEmployeeRoleAndRejectManagerType()
    {
        using var client = IntegrationTestFixture.CreateClient();

        // Attempting to register with EmployeeType="Manager" must fail validation (400)
        var managerAttempt = await client.PostAsJsonAsync("/api/auth/register", new RegisterDto
        {
            Email = $"mgr.attempt.{Guid.NewGuid():N}@attendance.com",
            Password = "Password123",
            FirstName = "Escalation",
            LastName = "Attempt",
            EmployeeType = "Manager"
        }, IntegrationTestFixture.JsonOptions);

        managerAttempt.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        // Valid registration must force Role=Employee
        var email = $"reg.emp.{Guid.NewGuid():N}@attendance.com";
        var registerRes = await client.PostAsJsonAsync("/api/auth/register", new RegisterDto
        {
            Email = email,
            Password = "Password123",
            FirstName = "Public",
            LastName = "Developer",
            Department = DepartmentType.Development,
            Band = BandType.Junior,
            EmployeeType = "Developer"
        }, IntegrationTestFixture.JsonOptions);

        registerRes.StatusCode.ShouldBe(HttpStatusCode.Created);
        var payload = await registerRes.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(IntegrationTestFixture.JsonOptions);
        payload.ShouldNotBeNull();
        payload.Success.ShouldBeTrue();
        payload.Data.ShouldNotBeNull();
        payload.Data.Role.ShouldBe(AppRoles.Employee);
        payload.Data.Roles.ShouldContain(AppRoles.Employee);
        payload.Data.Roles.ShouldNotContain(AppRoles.Admin);
        payload.Data.EmployeeId.ShouldNotBeNull();
    }

    [Test]
    public async Task RefreshToken_WhenReusedAfterRotation_ShouldReturnUnauthorizedAndRevokeSession()
    {
        using var client = IntegrationTestFixture.CreateClient();
        var initialAuth = await IntegrationTestFixture.LoginAsync(client, "qa.manual@attendance.com", "Employee123!");
        var firstRefreshToken = initialAuth.RefreshToken;

        // First rotation succeeds
        var firstRotateRes = await client.PostAsJsonAsync("/api/auth/refresh-token", new RefreshTokenRequestDto
        {
            RefreshToken = firstRefreshToken
        }, IntegrationTestFixture.JsonOptions);

        firstRotateRes.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rotatedPayload = await firstRotateRes.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(IntegrationTestFixture.JsonOptions);
        rotatedPayload.ShouldNotBeNull();
        rotatedPayload.Data.ShouldNotBeNull();
        var secondRefreshToken = rotatedPayload.Data.RefreshToken;
        secondRefreshToken.ShouldNotBe(firstRefreshToken);

        // Reusing the already-rotated token triggers reuse detection -> 401 and revokes all user tokens
        var reuseAttemptRes = await client.PostAsJsonAsync("/api/auth/refresh-token", new RefreshTokenRequestDto
        {
            RefreshToken = firstRefreshToken
        }, IntegrationTestFixture.JsonOptions);

        reuseAttemptRes.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        // Even the newer refresh token is now revoked in PostgreSQL
        var invalidatedFollowupRes = await client.PostAsJsonAsync("/api/auth/refresh-token", new RefreshTokenRequestDto
        {
            RefreshToken = secondRefreshToken
        }, IntegrationTestFixture.JsonOptions);

        invalidatedFollowupRes.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task RbacAndIdor_EmployeeCannotAccessOtherProfilesOrAuditLogs_WhileAdminCan()
    {
        var (empClient, empAuth) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("dev.backend@attendance.com", "Employee123!");
        using var _ = empClient;

        int otherEmployeeId;
        using (var scope = IntegrationTestFixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var other = await db.Employees.AsNoTracking().FirstAsync(e => e.Email == "qa.automation@attendance.com");
            otherEmployeeId = other.Id;
        }

        // Own employee profile -> 200 OK
        var ownProfileRes = await empClient.GetAsync($"/api/employee/{empAuth.EmployeeId}");
        ownProfileRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // Dashboard KPI is role-aware and safe for Employee -> 200 OK
        var dashboardRes = await empClient.GetAsync("/api/reports/dashboard");
        dashboardRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        // IDOR attempts on another employee's profile / attendance -> 403 Forbidden
        var otherProfileRes = await empClient.GetAsync($"/api/employee/{otherEmployeeId}");
        otherProfileRes.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        var otherAttendanceRes = await empClient.GetAsync($"/api/attendance/employee/{otherEmployeeId}");
        otherAttendanceRes.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Audit logs are Admin/Director only -> 403 Forbidden
        var empAuditRes = await empClient.GetAsync("/api/audit-logs");
        empAuditRes.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        // Admin has full executive access -> 200 OK
        var (adminClient, _) = await IntegrationTestFixture.CreateAuthenticatedClientAsync("admin@attendance.com", "Admin123!");
        using var __ = adminClient;

        var allEmployeesRes = await adminClient.GetAsync("/api/employee");
        allEmployeesRes.StatusCode.ShouldBe(HttpStatusCode.OK);

        var adminAuditRes = await adminClient.GetAsync("/api/audit-logs");
        adminAuditRes.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
