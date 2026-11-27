using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;
using StockApi.Features.Movements;

namespace StockApi.Tests;

public class StockServiceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private static int _seq;

    private record Fixture(int ProductId, int WarehouseA, int WarehouseB, int UserId);

    private async Task<Fixture> SeedAsync()
    {
        _ = factory.Server;
        var n = Interlocked.Increment(ref _seq);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var product = new Product { Sku = $"S-{n}", Name = "P" };
        var a = new Warehouse { Code = $"A-{n}", Name = "A" };
        var b = new Warehouse { Code = $"B-{n}", Name = "B" };
        var user = new User { Username = $"u-{n}", PasswordHash = "x", Role = Roles.Admin };
        db.AddRange(product, a, b, user);
        await db.SaveChangesAsync();
        return new Fixture(product.Id, a.Id, b.Id, user.Id);
    }

    private async Task<MovementResponse> RecordAsync(Fixture f, MovementType type, int warehouse, int? to, int quantity)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var svc = scope.ServiceProvider.GetRequiredService<StockService>();
        return await svc.RecordAsync(new MovementRequest(type, f.ProductId, warehouse, to, quantity), f.UserId, CancellationToken.None);
    }

    private async Task<int> StockAsync(Fixture f, int warehouse)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.StockLevels
            .Where(s => s.ProductId == f.ProductId && s.WarehouseId == warehouse)
            .Select(s => s.Quantity).SingleOrDefaultAsync();
    }

    private async Task<int> MovementCountAsync(Fixture f)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Movements.CountAsync(m => m.ProductId == f.ProductId);
    }

    [Fact]
    public async Task In_creates_then_increases_stock()
    {
        var f = await SeedAsync();

        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 10);
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 5);

        Assert.Equal(15, await StockAsync(f, f.WarehouseA));
    }

    [Fact]
    public async Task Out_reduces_stock_and_can_reach_zero()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 10);

        await RecordAsync(f, MovementType.Out, f.WarehouseA, null, 10);

        Assert.Equal(0, await StockAsync(f, f.WarehouseA));
    }

    [Fact]
    public async Task Out_beyond_stock_is_refused_and_changes_nothing()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 3);

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.Out, f.WarehouseA, null, 4));

        Assert.Equal(409, ex.Status);
        Assert.Equal(3, await StockAsync(f, f.WarehouseA));
        Assert.Equal(1, await MovementCountAsync(f));
    }

    [Fact]
    public async Task Out_with_no_stock_row_is_refused()
    {
        var f = await SeedAsync();

        var ex = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.Out, f.WarehouseA, null, 1));

        Assert.Equal(409, ex.Status);
    }

    [Fact]
    public async Task Transfer_moves_stock_between_warehouses()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 10);

        await RecordAsync(f, MovementType.Transfer, f.WarehouseA, f.WarehouseB, 4);

        Assert.Equal(6, await StockAsync(f, f.WarehouseA));
        Assert.Equal(4, await StockAsync(f, f.WarehouseB));
    }

    [Fact]
    public async Task Transfer_beyond_stock_is_atomic()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 2);

        await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.Transfer, f.WarehouseA, f.WarehouseB, 3));

        Assert.Equal(2, await StockAsync(f, f.WarehouseA));
        Assert.Equal(0, await StockAsync(f, f.WarehouseB));
        Assert.Equal(1, await MovementCountAsync(f));
    }

    [Fact]
    public async Task Transfer_to_same_warehouse_or_without_target_is_invalid()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 5);

        var same = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.Transfer, f.WarehouseA, f.WarehouseA, 1));
        var missing = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.Transfer, f.WarehouseA, null, 1));
        var extra = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.In, f.WarehouseA, f.WarehouseB, 1));

        Assert.All(new[] { same, missing, extra }, e => Assert.Equal(400, e.Status));
    }

    [Fact]
    public async Task Unknown_product_or_warehouse_returns_404()
    {
        var f = await SeedAsync();

        var product = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f with { ProductId = 999_999 }, MovementType.In, f.WarehouseA, null, 1));
        var warehouse = await Assert.ThrowsAsync<DomainException>(
            () => RecordAsync(f, MovementType.In, 999_999, null, 1));

        Assert.Equal(404, product.Status);
        Assert.Equal(404, warehouse.Status);
    }

    [Fact]
    public async Task Concurrent_outs_never_make_stock_negative()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 5);

        var results = await Task.WhenAll(Enumerable.Range(0, 20).Select(async _ =>
        {
            try
            {
                await RecordAsync(f, MovementType.Out, f.WarehouseA, null, 1);
                return true;
            }
            catch (DomainException ex) when (ex.Status == 409)
            {
                return false;
            }
        }));

        Assert.Equal(5, results.Count(ok => ok));
        Assert.Equal(0, await StockAsync(f, f.WarehouseA));
    }

    [Fact]
    public async Task Concurrent_transfers_conserve_total_stock()
    {
        var f = await SeedAsync();
        await RecordAsync(f, MovementType.In, f.WarehouseA, null, 10);

        // Certains transferts B vers A peuvent être refusés (B vide à cet instant) : seul le total compte.
        await Task.WhenAll(Enumerable.Range(0, 20).Select(async i =>
        {
            var (from, to) = i % 2 == 0 ? (f.WarehouseA, f.WarehouseB) : (f.WarehouseB, f.WarehouseA);
            try
            {
                await RecordAsync(f, MovementType.Transfer, from, to, 1);
            }
            catch (DomainException ex) when (ex.Status == 409)
            {
            }
        }));

        var a = await StockAsync(f, f.WarehouseA);
        var b = await StockAsync(f, f.WarehouseB);
        Assert.True(a >= 0 && b >= 0);
        Assert.Equal(10, a + b);
    }
}