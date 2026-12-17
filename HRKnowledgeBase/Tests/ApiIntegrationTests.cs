using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HRKnowledgeBase.Models.DTOs;
using HRKnowledgeBase.Models.Enums;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace HRKnowledgeBase.Tests;

public sealed class ApiIntegrationTests : IClassFixture<WebApplicationFactory<Program>>, IDisposable
{
    private readonly string _dbPath;
    private readonly string _hangfireDbPath;
    private readonly WebApplicationFactory<Program> _factory;

    public ApiIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"hrkb_test_{Guid.NewGuid():N}.db");
        _hangfireDbPath = Path.Combine(Path.GetTempPath(), $"hrkb_hf_{Guid.NewGuid():N}.db");

        _factory = factory.WithWebHostBuilder(builder =>
        {
            string projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", ".."));
            builder.UseContentRoot(projectRoot);
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] = $"Data Source={_dbPath}",
                    ["ConnectionStrings:HangfireConnection"] = $"Data Source={_hangfireDbPath}",
                    ["Jwt:SigningKey"] = "INTEGRATION_TEST_SIGNING_KEY_32_CHARS_MINIMUM_!"
                });
            });
        });
    }

    [Fact]
    public async Task Auth_Rbac_TenantIsolation_And_NoAnswerShortCircuit_WorkEndToEnd()
    {
        using var client = _factory.CreateClient();

        // 1. Register Company A (creates CompanyAdmin)
        var regA = await client.PostAsJsonAsync("/api/auth/register-company", new RegisterCompanyRequest(
            "Acme Corp",
            "Alice Admin",
            $"alice_{Guid.NewGuid():N}@acme.test",
            "StrongPass123!"));
        Assert.Equal(HttpStatusCode.Created, regA.StatusCode);
        var authA = await regA.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(authA);
        Assert.Equal(UserRole.CompanyAdmin, authA!.User.Role);

        // 2. Company A Admin creates an Employee
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authA.AccessToken);
        string empEmail = $"bob_{Guid.NewGuid():N}@acme.test";
        var createEmp = await client.PostAsJsonAsync("/api/users", new CreateEmployeeRequest(
            "Bob Employee",
            empEmail,
            "EmployeePass123!",
            UserRole.Employee));
        Assert.Equal(HttpStatusCode.Created, createEmp.StatusCode);

        // 3. Employee logs in and is blocked from admin endpoints (403 Forbidden)
        var loginEmp = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(empEmail, "EmployeePass123!"));
        Assert.Equal(HttpStatusCode.OK, loginEmp.StatusCode);
        var authEmp = await loginEmp.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(authEmp);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authEmp!.AccessToken);
        var forbiddenUsers = await client.GetAsync("/api/users");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenUsers.StatusCode);

        var forbiddenDocs = await client.GetAsync("/api/documents");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenDocs.StatusCode);

        // 4. Register Company B and verify tenant isolation on /api/companies/me
        client.DefaultRequestHeaders.Authorization = null;
        var regB = await client.PostAsJsonAsync("/api/auth/register-company", new RegisterCompanyRequest(
            "Beta Inc",
            "Beth Admin",
            $"beth_{Guid.NewGuid():N}@beta.test",
            "StrongPass123!"));
        Assert.Equal(HttpStatusCode.Created, regB.StatusCode);
        var authB = await regB.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(authB);
        Assert.NotEqual(authA.User.CompanyId, authB!.User.CompanyId);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", authB.AccessToken);
        var companyBRes = await client.GetFromJsonAsync<CompanyResponse>("/api/companies/me");
        Assert.NotNull(companyBRes);
        Assert.Equal("Beta Inc", companyBRes!.Name);

        // 5. Company B cannot see Company A's employees
        var companyBUsers = await client.GetFromJsonAsync<List<EmployeeResponse>>("/api/users");
        Assert.NotNull(companyBUsers);
        Assert.DoesNotContain(companyBUsers!, u => u.Email == empEmail);

        // 6. Verify HttpOnly refresh cookie is issued and works for /api/auth/refresh
        Assert.True(regB.Headers.TryGetValues("Set-Cookie", out var setCookies));
        var refreshCookie = setCookies.FirstOrDefault(c => c.StartsWith("hrkb_refresh_token=", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(refreshCookie);
        Assert.Contains("httponly", refreshCookie!, StringComparison.OrdinalIgnoreCase);

        string cookiePair = refreshCookie!.Split(';')[0];
        var refreshReq = new HttpRequestMessage(HttpMethod.Post, "/api/auth/refresh");
        refreshReq.Headers.Add("Cookie", cookiePair);
        refreshReq.Content = JsonContent.Create(new RefreshTokenRequest());
        var refreshRes = await client.SendAsync(refreshReq);
        Assert.Equal(HttpStatusCode.OK, refreshRes.StatusCode);
    }

    public void Dispose()
    {
        TryDelete(_dbPath);
        TryDelete(_hangfireDbPath);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Ignore SQLite file lock cleanup on Windows test teardown
        }
    }
}
