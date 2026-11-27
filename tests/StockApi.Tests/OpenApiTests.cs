using System.Net;
using System.Text.Json;

namespace StockApi.Tests;

public class OpenApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private async Task<JsonElement> GetDocumentAsync()
    {
        var response = await factory.CreateClient().GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Document_is_public_and_openapi_3_2()
    {
        var doc = await GetDocumentAsync();

        Assert.StartsWith("3.2", doc.GetProperty("openapi").GetString());
        var paths = doc.GetProperty("paths");
        foreach (var path in new[] { "/products", "/warehouses", "/movements", "/stock", "/alerts/low-stock", "/auth/login", "/users", "/health" })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"chemin absent : {path}");
        }
    }

    [Fact]
    public async Task Bearer_scheme_is_declared_and_only_required_on_protected_routes()
    {
        var doc = await GetDocumentAsync();

        var scheme = doc.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", scheme.GetProperty("type").GetString());
        Assert.Equal("bearer", scheme.GetProperty("scheme").GetString());
        var paths = doc.GetProperty("paths");
        Assert.True(paths.GetProperty("/products").GetProperty("get").TryGetProperty("security", out _));
        Assert.True(paths.GetProperty("/movements").GetProperty("post").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/health").GetProperty("get").TryGetProperty("security", out _));
        Assert.False(paths.GetProperty("/auth/login").GetProperty("post").TryGetProperty("security", out _));
    }

    [Fact]
    public async Task Health_is_grouped_under_the_sante_tag()
    {
        var doc = await GetDocumentAsync();

        var tags = doc.GetProperty("paths").GetProperty("/health").GetProperty("get").GetProperty("tags")
            .EnumerateArray().Select(t => t.GetString()!).ToArray();

        Assert.Equal(["Santé"], tags);
    }

    [Fact]
    public async Task Movement_type_is_documented_as_a_string_enum()
    {
        var doc = await GetDocumentAsync();

        var values = doc.GetProperty("components").GetProperty("schemas").GetProperty("MovementType")
            .GetProperty("enum").EnumerateArray().Select(v => v.GetString()!).ToArray();

        Assert.Equal(["in", "out", "transfer"], values);
    }
}