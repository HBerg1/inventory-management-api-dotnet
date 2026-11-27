using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;

using StockApi.Domain;
using StockApi.Features.Auth;

namespace StockApi.Tests;

/// <summary>API de test : une base SQLite temporaire par instance (même moteur qu'en production).</summary>
public class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"stock-test-{Guid.NewGuid():N}.db");

    public const string AdminUsername = "admin";
    public const string AdminPassword = "Admin-password-1";
    public const string TestJwtKey = "test-only-jwt-key-0123456789-abcdefghij";

    /// <summary>Client authentifié. Le rôle lecteur est créé à la volée par l'admin.</summary>
    public async Task<HttpClient> CreateClientAsync(string role = Roles.Admin)
    {
        var username = AdminUsername;
        var password = AdminPassword;
        if (role != Roles.Admin)
        {
            var admin = await CreateClientAsync();
            username = $"user-{Guid.NewGuid():N}";
            password = "Reader-password-1";
            var created = await admin.PostAsJsonAsync("/users", new CreateUserRequest(username, password, role));
            created.EnsureSuccessStatusCode();
        }

        var client = CreateClient();
        var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(username, password));
        login.EnsureSuccessStatusCode();
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token!.AccessToken);
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = $"Data Source={_dbPath}",
                ["JWT_KEY"] = TestJwtKey,
                ["RateLimit:LoginPerMinute"] = "100000",
                ["ADMIN_USERNAME"] = AdminUsername,
                ["ADMIN_PASSWORD"] = AdminPassword,
            }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _dbPath, _dbPath + "-shm", _dbPath + "-wal" })
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }
}