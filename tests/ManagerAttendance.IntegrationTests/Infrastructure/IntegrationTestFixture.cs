using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ManagerAttendance.Common;
using ManagerAttendance.DTOs;
using ManagerAttendance.IntegrationTests.Infrastructure;
using NUnit.Framework;
using Shouldly;

namespace ManagerAttendance.IntegrationTests;

[SetUpFixture]
public class IntegrationTestFixture
{
    public static PostgresWebApplicationFactory Factory { get; private set; } = null!;

    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [OneTimeSetUp]
    public async Task GlobalSetupAsync()
    {
        Factory = new PostgresWebApplicationFactory();
        await Factory.InitializeAsync();

        // Ensure host initializes, runs EF Core migrations, and completes DatabaseSeeder
        using var warmupClient = Factory.CreateClient();
        var healthResponse = await warmupClient.GetAsync("/health");
        healthResponse.EnsureSuccessStatusCode();
    }

    [OneTimeTearDown]
    public async Task GlobalTeardownAsync()
    {
        await Factory.DisposeAsync();
    }

    public static HttpClient CreateClient() => Factory.CreateClient();

    public static async Task<AuthResponseDto> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginDto
        {
            Email = email,
            Password = password
        }, JsonOptions);

        response.IsSuccessStatusCode.ShouldBeTrue(
            $"Login failed for {email} with status {(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        var payload = await response.Content.ReadFromJsonAsync<ApiResponse<AuthResponseDto>>(JsonOptions);
        payload.ShouldNotBeNull();
        payload.Success.ShouldBeTrue();
        payload.Data.ShouldNotBeNull();
        return payload.Data;
    }

    public static async Task<(HttpClient Client, AuthResponseDto Auth)> CreateAuthenticatedClientAsync(string email, string password)
    {
        var client = Factory.CreateClient();
        var auth = await LoginAsync(client, email, password);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth);
    }
}
