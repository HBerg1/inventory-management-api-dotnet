using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Tests;

public class DatabaseTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private AppDbContext NewContext()
    {
        _ = factory.Server; // démarre l'hôte (applique les migrations)
        return factory.Services.CreateScope().ServiceProvider.GetRequiredService<AppDbContext>();
    }

    [Fact]
    public async Task Duplicate_sku_is_rejected()
    {
        await using var db = NewContext();
        db.Products.Add(new Product { Sku = "DUP", Name = "A" });
        await db.SaveChangesAsync();

        db.Products.Add(new Product { Sku = "DUP", Name = "B" });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Negative_stock_is_rejected_by_check_constraint()
    {
        await using var db = NewContext();
        var product = new Product { Sku = "NEG", Name = "P" };
        var warehouse = new Warehouse { Code = "W-NEG", Name = "W" };
        db.AddRange(product, warehouse);
        await db.SaveChangesAsync();

        db.StockLevels.Add(new StockLevel { ProductId = product.Id, WarehouseId = warehouse.Id, Quantity = -1 });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Product_used_by_stock_cannot_be_deleted()
    {
        await using var db = NewContext();
        var product = new Product { Sku = "FK", Name = "P" };
        var warehouse = new Warehouse { Code = "W-FK", Name = "W" };
        db.AddRange(product, warehouse);
        await db.SaveChangesAsync();
        db.StockLevels.Add(new StockLevel { ProductId = product.Id, WarehouseId = warehouse.Id, Quantity = 1 });
        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<SqliteException>(
            () => db.Products.Where(p => p.Id == product.Id).ExecuteDeleteAsync());
    }
}