using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

using StockApi.Features.Auth;

namespace StockApi.Tests;

public class HardeningTests
{
    private static WebApplicationFactoryHolder Override(params (string Key, string Value)[] settings)
    {
        var inner = new ApiFactory();
        var derived = inner.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(settings.ToDictionary(s => s.Key, s => (string?)s.Value))));
        return new WebApplicationFactoryHolder(inner, derived);
    }

    private sealed class WebApplicationFactoryHolder(ApiFactory inner, Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> derived) : IDisposable
    {
        public HttpClient CreateClient() => derived.CreateClient();

        public void Dispose()
        {
            derived.Dispose();
            inner.Dispose();
        }
    }

    [Theory]
    [InlineData("change-me-with-at-least-32-characters-long")]
    [InlineData("CHANGE-ME-with-at-least-32-characters-long")]
    public void Example_jwt_key_prevents_startup(string key)
    {
        using var factory = Override(("JWT_KEY", key));

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("JWT_KEY", ex.ToString());
    }

    [Theory]
    [InlineData("change-me")]
    [InlineData("court")]
    public void Weak_or_example_admin_password_prevents_startup(string password)
    {
        using var factory = Override(("ADMIN_PASSWORD", password));

        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("ADMIN_PASSWORD", ex.ToString());
    }

    [Fact]
    public void Placeholder_detection_only_matches_the_example_prefix()
    {
        Assert.True(SecretChecks.IsPlaceholder("change-me"));
        Assert.True(SecretChecks.IsPlaceholder("Change-Me-please"));
        Assert.False(SecretChecks.IsPlaceholder("test-only-jwt-key-0123456789-abcdefghij"));
        Assert.False(SecretChecks.IsPlaceholder(null));
    }

    [Fact]
    public async Task Login_is_rate_limited_per_client_and_returns_429_with_retry_after()
    {
        using var factory = Override(("RateLimit:LoginPerMinute", "3"));
        var client = factory.CreateClient();
        var wrong = new LoginRequest(ApiFactory.AdminUsername, "mauvais-mot-de-passe");

        for (var i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/auth/login", wrong)).StatusCode);
        }

        var blocked = await client.PostAsJsonAsync("/auth/login", wrong);
        var blockedEvenIfCorrect = await client.PostAsJsonAsync(
            "/auth/login", new LoginRequest(ApiFactory.AdminUsername, ApiFactory.AdminPassword));

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, blockedEvenIfCorrect.StatusCode);
        Assert.True(blocked.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }
}