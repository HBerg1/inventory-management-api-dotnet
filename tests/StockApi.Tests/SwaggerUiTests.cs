using System.Net;

namespace StockApi.Tests;

public class SwaggerUiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient(new() { AllowAutoRedirect = false });

    [Fact]
    public async Task Swagger_redirects_to_the_ui_page()
    {
        var response = await _client.GetAsync("/swagger");

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.EndsWith("swagger/index.html", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Ui_is_public_and_points_to_the_openapi_document()
    {
        var page = await _client.GetAsync("/swagger/index.html");
        var config = await _client.GetAsync("/swagger/index.js");

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        Assert.Equal(HttpStatusCode.OK, config.StatusCode);
        Assert.Contains("/openapi/v1.json", await config.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Embedded_swagger_ui_understands_openapi_3_2()
    {
        var response = await _client.GetAsync("/swagger/swagger-ui-bundle.js");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("version=3.2.0", await response.Content.ReadAsStringAsync());
    }
}