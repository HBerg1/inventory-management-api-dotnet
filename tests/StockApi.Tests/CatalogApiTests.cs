using System.Net;
using System.Net.Http.Json;

using Microsoft.Extensions.DependencyInjection;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;
using StockApi.Features.Products;
using StockApi.Features.Warehouses;

namespace StockApi.Tests;

public class CatalogApiTests(ApiFactory factory) : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private HttpClient _client = null!;

    public async Task InitializeAsync() => _client = await factory.CreateClientAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Product_crud_roundtrip()
    {
        var created = await _client.PostAsJsonAsync("/products", new ProductRequest("CRUD-1", "Vis", 5));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var product = await created.Content.ReadFromJsonAsync<ProductResponse>();
        Assert.NotNull(product);
        Assert.Equal($"/products/{product.Id}", created.Headers.Location?.OriginalString);

        var updated = await _client.PutAsJsonAsync($"/products/{product.Id}", new ProductRequest("CRUD-1", "Vis inox", 8));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var fetched = await _client.GetFromJsonAsync<ProductResponse>($"/products/{product.Id}");
        Assert.Equal(("Vis inox", 8), (fetched!.Name, fetched.LowStockThreshold));

        var deleted = await _client.DeleteAsync($"/products/{product.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/products/{product.Id}")).StatusCode);
    }

    [Fact]
    public async Task Duplicate_sku_returns_409_problem_details()
    {
        await _client.PostAsJsonAsync("/products", new ProductRequest("DUP-1", "A", 0));

        var response = await _client.PostAsJsonAsync("/products", new ProductRequest("DUP-1", "B", 0));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Update_to_an_existing_sku_returns_409()
    {
        await _client.PostAsJsonAsync("/products", new ProductRequest("UPD-A", "A", 0));
        var b = await (await _client.PostAsJsonAsync("/products", new ProductRequest("UPD-B", "B", 0)))
            .Content.ReadFromJsonAsync<ProductResponse>();

        var response = await _client.PutAsJsonAsync($"/products/{b!.Id}", new ProductRequest("UPD-A", "B", 0));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [InlineData("", "Nom", 0)]
    [InlineData("SKU", "", 0)]
    [InlineData("SKU", "Nom", -1)]
    public async Task Invalid_product_returns_400(string sku, string name, int threshold)
    {
        var response = await _client.PostAsJsonAsync("/products", new ProductRequest(sku, name, threshold));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Unknown_product_returns_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/products/999999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/products/999999")).StatusCode);
    }

    [Fact]
    public async Task Product_list_is_paginated_with_total_count()
    {
        for (var i = 1; i <= 3; i++)
        {
            await _client.PostAsJsonAsync("/products", new ProductRequest($"PAGE-{i}", $"P{i}", 0));
        }

        var page = await _client.GetFromJsonAsync<PagedResult<ProductResponse>>("/products?page=2&pageSize=2");

        Assert.NotNull(page);
        Assert.Equal(2, page.Page);
        Assert.Equal(2, page.PageSize);
        Assert.True(page.TotalCount >= 3);
        Assert.NotEmpty(page.Items);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.GetAsync("/products?pageSize=1000")).StatusCode);
    }

    [Fact]
    public async Task Warehouse_crud_and_duplicate_code()
    {
        var created = await _client.PostAsJsonAsync("/warehouses", new WarehouseRequest("WH-1", "Principal"));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var warehouse = await created.Content.ReadFromJsonAsync<WarehouseResponse>();

        Assert.Equal(HttpStatusCode.Conflict,
            (await _client.PostAsJsonAsync("/warehouses", new WarehouseRequest("WH-1", "Autre"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.PutAsJsonAsync($"/warehouses/{warehouse!.Id}", new WarehouseRequest("WH-1", "Renommé"))).StatusCode);
        Assert.Equal("Renommé", (await _client.GetFromJsonAsync<WarehouseResponse>($"/warehouses/{warehouse.Id}"))!.Name);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostAsJsonAsync("/warehouses", new WarehouseRequest("", "X"))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/warehouses/{warehouse.Id}")).StatusCode);
    }

    [Fact]
    public async Task Entities_with_movements_cannot_be_deleted()
    {
        var product = await (await _client.PostAsJsonAsync("/products", new ProductRequest("MOV-1", "P", 0)))
            .Content.ReadFromJsonAsync<ProductResponse>();
        var warehouse = await (await _client.PostAsJsonAsync("/warehouses", new WarehouseRequest("WH-MOV", "W")))
            .Content.ReadFromJsonAsync<WarehouseResponse>();
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var user = new User { Username = "u-mov", PasswordHash = "x", Role = Roles.Admin };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            db.Movements.Add(new Movement
            {
                Type = MovementType.In,
                ProductId = product!.Id,
                ToWarehouseId = warehouse!.Id,
                Quantity = 1,
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = user.Id,
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/products/{product!.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await _client.DeleteAsync($"/warehouses/{warehouse!.Id}")).StatusCode);
    }
}