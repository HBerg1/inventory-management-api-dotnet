using System.Net;
using System.Net.Http.Json;

using StockApi.Common;
using StockApi.Domain;
using StockApi.Features.Movements;
using StockApi.Features.Products;
using StockApi.Features.Stock;
using StockApi.Features.Warehouses;

namespace StockApi.Tests;

public class MovementApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static int _seq;
    private HttpClient _admin = null!;
    private HttpClient _reader = null!;

    public async Task InitializeAsync()
    {
        _admin = await factory.CreateClientAsync();
        _reader = await factory.CreateClientAsync(Roles.Reader);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<(int Product, int WarehouseA, int WarehouseB)> SeedAsync(int threshold = 0)
    {
        var n = Interlocked.Increment(ref _seq);
        var p = await (await _admin.PostAsJsonAsync("/products", new ProductRequest($"M-{n}", "P", threshold)))
            .Content.ReadFromJsonAsync<ProductResponse>();
        var a = await (await _admin.PostAsJsonAsync("/warehouses", new WarehouseRequest($"MA-{n}", "A")))
            .Content.ReadFromJsonAsync<WarehouseResponse>();
        var b = await (await _admin.PostAsJsonAsync("/warehouses", new WarehouseRequest($"MB-{n}", "B")))
            .Content.ReadFromJsonAsync<WarehouseResponse>();
        return (p!.Id, a!.Id, b!.Id);
    }

    private Task<HttpResponseMessage> PostAsync(HttpClient client, MovementRequest request) =>
        client.PostAsJsonAsync("/movements", request, TestJson.Options);

    [Fact]
    public async Task Full_flow_in_transfer_out_with_stock_view()
    {
        var (product, a, b) = await SeedAsync();

        var entry = await PostAsync(_admin, new MovementRequest(MovementType.In, product, a, null, 10));
        var transfer = await PostAsync(_admin, new MovementRequest(MovementType.Transfer, product, a, b, 4));
        var exit = await PostAsync(_admin, new MovementRequest(MovementType.Out, product, b, null, 1));

        Assert.Equal(HttpStatusCode.Created, entry.StatusCode);
        Assert.Equal(HttpStatusCode.Created, transfer.StatusCode);
        Assert.Equal(HttpStatusCode.Created, exit.StatusCode);
        var created = await entry.Content.ReadFromJsonAsync<MovementResponse>(TestJson.Options);
        Assert.Equal(MovementType.In, created!.Type);
        var stock = await _reader.GetFromJsonAsync<PagedResult<StockResponse>>($"/stock?productId={product}", TestJson.Options);
        Assert.Equal(2, stock!.TotalCount);
        Assert.Equal(6, stock.Items.Single(s => s.WarehouseId == a).Quantity);
        Assert.Equal(3, stock.Items.Single(s => s.WarehouseId == b).Quantity);
        var onlyA = await _reader.GetFromJsonAsync<PagedResult<StockResponse>>(
            $"/stock?productId={product}&warehouseId={a}", TestJson.Options);
        Assert.Single(onlyA!.Items);
    }

    [Fact]
    public async Task Negative_stock_returns_409_and_records_nothing()
    {
        var (product, a, _) = await SeedAsync();
        await PostAsync(_admin, new MovementRequest(MovementType.In, product, a, null, 2));

        var response = await PostAsync(_admin, new MovementRequest(MovementType.Out, product, a, null, 3));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var list = await _admin.GetFromJsonAsync<PagedResult<MovementResponse>>($"/movements?productId={product}", TestJson.Options);
        Assert.Equal(1, list!.TotalCount);
    }

    [Fact]
    public async Task Reader_cannot_post_but_can_list()
    {
        var (product, a, _) = await SeedAsync();

        Assert.Equal(HttpStatusCode.Forbidden,
            (await PostAsync(_reader, new MovementRequest(MovementType.In, product, a, null, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _reader.GetAsync("/movements")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/movements")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/stock")).StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1_000_001)]
    public async Task Invalid_quantity_returns_400(int quantity)
    {
        var (product, a, _) = await SeedAsync();

        var response = await PostAsync(_admin, new MovementRequest(MovementType.In, product, a, null, quantity));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_movement_type_returns_400()
    {
        var response = await _admin.PostAsync("/movements", new StringContent(
            """{"type":"explode","productId":1,"warehouseId":1,"quantity":1}""",
            System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_type_filter_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await _reader.GetAsync("/movements?type=banane")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _reader.GetAsync("/movements?type=7")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _reader.GetAsync("/movements?type=IN")).StatusCode);
    }

    [Fact]
    public async Task Movements_are_listed_newest_first_with_filters_and_paging()
    {
        var (product, a, b) = await SeedAsync();
        await PostAsync(_admin, new MovementRequest(MovementType.In, product, a, null, 5));
        await PostAsync(_admin, new MovementRequest(MovementType.Transfer, product, a, b, 2));
        await PostAsync(_admin, new MovementRequest(MovementType.Out, product, a, null, 1));

        var all = await _reader.GetFromJsonAsync<PagedResult<MovementResponse>>($"/movements?productId={product}", TestJson.Options);
        var transfers = await _reader.GetFromJsonAsync<PagedResult<MovementResponse>>(
            $"/movements?productId={product}&type=transfer", TestJson.Options);
        var forB = await _reader.GetFromJsonAsync<PagedResult<MovementResponse>>(
            $"/movements?warehouseId={b}", TestJson.Options);
        var page = await _reader.GetFromJsonAsync<PagedResult<MovementResponse>>(
            $"/movements?productId={product}&page=2&pageSize=2", TestJson.Options);

        Assert.Equal(3, all!.TotalCount);
        Assert.Equal(MovementType.Out, all.Items[0].Type);
        Assert.Single(transfers!.Items);
        Assert.Single(forB!.Items);
        Assert.Equal(3, page!.TotalCount);
        Assert.Single(page.Items);
    }

    [Fact]
    public async Task Low_stock_alert_uses_total_across_warehouses_and_inclusive_threshold()
    {
        var (product, a, b) = await SeedAsync(threshold: 5);
        var (other, otherWarehouse, _) = await SeedAsync(threshold: 5);
        await PostAsync(_admin, new MovementRequest(MovementType.In, product, a, null, 3));
        await PostAsync(_admin, new MovementRequest(MovementType.In, product, b, null, 3));
        await PostAsync(_admin, new MovementRequest(MovementType.In, other, otherWarehouse, null, 5));

        var alerts = await _reader.GetFromJsonAsync<PagedResult<LowStockResponse>>("/alerts/low-stock?pageSize=100", TestJson.Options);

        Assert.DoesNotContain(alerts!.Items, x => x.ProductId == product);
        Assert.Contains(alerts.Items, x => x.ProductId == other && x.TotalQuantity == 5);

        await PostAsync(_admin, new MovementRequest(MovementType.Out, product, a, null, 1));
        alerts = await _reader.GetFromJsonAsync<PagedResult<LowStockResponse>>("/alerts/low-stock?pageSize=100", TestJson.Options);
        Assert.Contains(alerts!.Items, x => x.ProductId == product && x.TotalQuantity == 5);
    }
}