using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;

namespace ManagerAttendance.IntegrationTests.Infrastructure;

public sealed class PostgresWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly PostgreSqlContainer _postgresContainer = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("ManagerAttendanceIntegrationDb")
        .WithUsername("postgres")
        .WithPassword("IntegrationTestPass123!")
        .Build();

    public string ConnectionString => _postgresContainer.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgresContainer.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgresContainer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["ConnectionStrings:Redis"] = string.Empty,
                ["Hangfire:Enabled"] = "false",
                ["EnableHttpsRedirection"] = "false",
                ["RateLimiting:AuthPermitLimit"] = "1000",
                ["RateLimiting:AuthWindowSeconds"] = "60",
                ["RateLimiting:ApiPermitLimit"] = "10000",
                ["JwtSettings:Secret"] = "IntegrationTestSuperSecretKeyForManagerAttendance123!",
                ["JwtSettings:Issuer"] = "ManagerAttendanceIntegrationTests",
                ["JwtSettings:Audience"] = "ManagerAttendanceClients",
                ["JwtSettings:ExpiryMinutes"] = "15",
                ["JwtSettings:RefreshTokenExpiryDays"] = "7",
                ["JwtSettings:RequireHttpsMetadata"] = "false"
            };

            configBuilder.AddInMemoryCollection(overrides);
        });
    }
}
