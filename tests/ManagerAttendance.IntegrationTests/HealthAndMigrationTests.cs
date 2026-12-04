using System.Net;
using System.Text.Json;
using ManagerAttendance.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.IntegrationTests;

[TestFixture]
public class HealthAndMigrationTests
{
    [Test]
    public async Task HealthAndSwaggerEndpoints_ShouldReturnOkWithHealthyPostgreSql()
    {
        using var client = IntegrationTestFixture.CreateClient();

        var liveness = await client.GetAsync("/health");
        liveness.StatusCode.ShouldBe(HttpStatusCode.OK);

        var readiness = await client.GetAsync("/health/ready");
        readiness.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await readiness.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        doc.RootElement.GetProperty("status").GetString().ShouldBe("Healthy");

        var swagger = await client.GetAsync("/swagger/v1/swagger.json");
        swagger.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task PostgreSqlDatabase_ShouldHaveAppliedMigrationsAndSeededDomainData()
    {
        using var scope = IntegrationTestFixture.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

        dbContext.Database.IsNpgsql().ShouldBeTrue();

        var appliedMigrations = (await dbContext.Database.GetAppliedMigrationsAsync()).ToList();
        appliedMigrations.ShouldNotBeEmpty();

        var pendingMigrations = (await dbContext.Database.GetPendingMigrationsAsync()).ToList();
        pendingMigrations.ShouldBeEmpty();

        (await userManager.FindByEmailAsync("admin@attendance.com")).ShouldNotBeNull();
        (await userManager.FindByEmailAsync("director@attendance.com")).ShouldNotBeNull();
        (await userManager.FindByEmailAsync("hr@attendance.com")).ShouldNotBeNull();
        (await userManager.FindByEmailAsync("manager.it@attendance.com")).ShouldNotBeNull();
        (await userManager.FindByEmailAsync("dev.backend@attendance.com")).ShouldNotBeNull();

        (await dbContext.Employees.CountAsync()).ShouldBeGreaterThanOrEqualTo(8);
        (await dbContext.Departments.CountAsync()).ShouldBeGreaterThanOrEqualTo(5);
        (await dbContext.WorkShifts.AnyAsync(s => s.IsDefault)).ShouldBeTrue();
        (await dbContext.LeaveTypes.AnyAsync(lt => lt.Code == "ANNUAL")).ShouldBeTrue();
    }
}
