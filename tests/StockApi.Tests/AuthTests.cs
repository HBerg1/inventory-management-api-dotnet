using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

using StockApi.Domain;
using StockApi.Features.Auth;
using StockApi.Features.Products;

namespace StockApi.Tests;

public class AuthTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData("/products")]
    [InlineData("/products/1")]
    [InlineData("/warehouses")]
    public async Task Protected_routes_return_401_without_token(string url)
    {
        var response = await factory.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Health_and_login_are_public()
    {
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/auth/login", new LoginRequest("nobody", "whatever"))).StatusCode);
    }

    [Fact]
    public async Task Wrong_password_returns_401_problem_details()
    {
        var response = await factory.CreateClient().PostAsJsonAsync(
            "/auth/login", new LoginRequest(ApiFactory.AdminUsername, "mauvais-mot-de-passe"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Login_returns_a_bearer_token_that_works()
    {
        var client = factory.CreateClient();

        var login = await client.PostAsJsonAsync(
            "/auth/login", new LoginRequest(ApiFactory.AdminUsername, ApiFactory.AdminPassword));
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal("Bearer", token!.TokenType);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/products")).StatusCode);
    }

    [Fact]
    public async Task Tampered_token_returns_401()
    {
        var client = await factory.CreateClientAsync();
        var token = client.DefaultRequestHeaders.Authorization!.Parameter!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token[..^3] + "abc");

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/products")).StatusCode);
    }

    [Fact]
    public async Task Reader_can_read_but_not_write()
    {
        var admin = await factory.CreateClientAsync();
        await admin.PostAsJsonAsync("/products", new ProductRequest("AUTH-1", "P", 0));
        var reader = await factory.CreateClientAsync(Roles.Reader);

        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync("/products")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PostAsJsonAsync("/products", new ProductRequest("AUTH-2", "P", 0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PutAsJsonAsync("/products/1", new ProductRequest("AUTH-1", "P", 0))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.DeleteAsync("/products/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await reader.PostAsJsonAsync("/users", new CreateUserRequest("hacker-1", "Password-123", Roles.Admin))).StatusCode);
    }

    [Fact]
    public async Task Admin_creates_users_with_validation()
    {
        var admin = await factory.CreateClientAsync();
        var name = $"new-{Guid.NewGuid():N}";

        var created = await admin.PostAsJsonAsync("/users", new CreateUserRequest(name, "Password-123", Roles.Reader));
        var duplicate = await admin.PostAsJsonAsync("/users", new CreateUserRequest(name, "Password-123", Roles.Reader));
        var badRole = await admin.PostAsJsonAsync("/users", new CreateUserRequest("someone-1", "Password-123", "root"));
        var shortPassword = await admin.PostAsJsonAsync("/users", new CreateUserRequest("someone-2", "short", Roles.Reader));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badRole.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, shortPassword.StatusCode);
        Assert.DoesNotContain("Password-123", await created.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Missing_jwt_key_prevents_startup()
    {
        using var noKey = new ApiFactory().WithWebHostBuilder(b =>
            b.ConfigureAppConfiguration((_, c) => c.AddInMemoryCollection(new Dictionary<string, string?> { ["JWT_KEY"] = "trop-court" })));

        Assert.Throws<InvalidOperationException>(() => noKey.CreateClient());
    }
}