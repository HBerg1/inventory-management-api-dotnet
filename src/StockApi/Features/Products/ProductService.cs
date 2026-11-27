using Microsoft.EntityFrameworkCore;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Features.Products;

public class ProductService(AppDbContext db)
{
    public Task<PagedResult<ProductResponse>> ListAsync(int? page, int? pageSize, CancellationToken ct) =>
        db.Products.AsNoTracking().OrderBy(p => p.Id)
            .Select(p => new ProductResponse(p.Id, p.Sku, p.Name, p.LowStockThreshold))
            .ToPagedAsync(page, pageSize, ct);

    public async Task<ProductResponse> GetAsync(int id, CancellationToken ct)
    {
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw DomainException.NotFound("Produit");
        return ToResponse(product);
    }

    public async Task<ProductResponse> CreateAsync(ProductRequest request, CancellationToken ct)
    {
        await EnsureSkuIsFreeAsync(request.Sku, null, ct);
        var product = new Product { Sku = request.Sku, Name = request.Name, LowStockThreshold = request.LowStockThreshold };
        db.Products.Add(product);
        await SaveAsync(ct);
        return ToResponse(product);
    }

    public async Task<ProductResponse> UpdateAsync(int id, ProductRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw DomainException.NotFound("Produit");
        await EnsureSkuIsFreeAsync(request.Sku, id, ct);
        product.Sku = request.Sku;
        product.Name = request.Name;
        product.LowStockThreshold = request.LowStockThreshold;
        await SaveAsync(ct);
        return ToResponse(product);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw DomainException.NotFound("Produit");
        var used = await db.Movements.AnyAsync(m => m.ProductId == id, ct)
            || await db.StockLevels.AnyAsync(s => s.ProductId == id, ct);
        if (used)
        {
            throw DomainException.Conflict("Suppression impossible", "Ce produit a des mouvements ou du stock.");
        }

        db.Products.Remove(product);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureSkuIsFreeAsync(string sku, int? ignoreId, CancellationToken ct)
    {
        if (await db.Products.AnyAsync(p => p.Sku == sku && p.Id != ignoreId, ct))
        {
            throw DomainException.Conflict("SKU déjà utilisé", $"Le SKU '{sku}' existe déjà.");
        }
    }

    // Filet de sécurité : deux requêtes simultanées avec le même SKU passent la vérification, pas l'index unique.
    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw DomainException.Conflict("SKU déjà utilisé");
        }
    }

    private static ProductResponse ToResponse(Product p) => new(p.Id, p.Sku, p.Name, p.LowStockThreshold);
}