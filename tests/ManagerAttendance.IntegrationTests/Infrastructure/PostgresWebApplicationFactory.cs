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

    private readonly Dictionary<string, string?> _previousEnvVars = new(StringComparer.Ordinal);

    public string ConnectionString => _postgresContainer.GetConnectionString();

    private IReadOnlyDictionary<string, string> GetTestEnvironmentVariables() =>
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__DefaultConnection"] = ConnectionString,
            ["Hangfire__Enabled"] = "false",
            ["Swagger__Enabled"] = "true",
            ["EnableHttpsRedirection"] = "false",
            ["RateLimiting__AuthPermitLimit"] = "1000",
            ["RateLimiting__AuthWindowSeconds"] = "60",
            ["RateLimiting__ApiPermitLimit"] = "10000",
            ["JwtSettings__Secret"] = "IntegrationTestSuperSecretKeyForManagerAttendance123!",
            ["JwtSettings__Issuer"] = "ManagerAttendanceIntegrationTests",
            ["JwtSettings__Audience"] = "ManagerAttendanceClients",
            ["JwtSettings__ExpiryMinutes"] = "15",
            ["JwtSettings__RefreshTokenExpiryDays"] = "7",
            ["JwtSettings__RequireHttpsMetadata"] = "false"
        };

    public async Task InitializeAsync()
    {
        await _postgresContainer.StartAsync();

        foreach (var (key, value) in GetTestEnvironmentVariables())
        {
            _previousEnvVars[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();

        foreach (var (key, previousValue) in _previousEnvVars)
        {
            Environment.SetEnvironmentVariable(key, previousValue);
        }

        await _postgresContainer.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, configBuilder) =>
        {
            var overrides = new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["ConnectionStrings:Redis"] = string.Empty,
                ["Hangfire:Enabled"] = "false",
                ["Swagger:Enabled"] = "true",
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
