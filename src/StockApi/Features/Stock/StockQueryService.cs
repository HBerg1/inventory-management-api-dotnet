using Microsoft.EntityFrameworkCore;

using StockApi.Common;
using StockApi.Data;

namespace StockApi.Features.Stock;

public record StockResponse(int ProductId, string Sku, int WarehouseId, string WarehouseCode, int Quantity);

public record LowStockResponse(int ProductId, string Sku, string Name, int TotalQuantity, int LowStockThreshold);

public class StockQueryService(AppDbContext db)
{
    public Task<PagedResult<StockResponse>> ListAsync(
        int? productId, int? warehouseId, int? page, int? pageSize, CancellationToken ct)
    {
        var query = db.StockLevels.AsNoTracking().AsQueryable();
        if (productId is not null)
        {
            query = query.Where(s => s.ProductId == productId);
        }

        if (warehouseId is not null)
        {
            query = query.Where(s => s.WarehouseId == warehouseId);
        }

        return (from s in query
                join p in db.Products on s.ProductId equals p.Id
                join w in db.Warehouses on s.WarehouseId equals w.Id
                orderby p.Id, w.Id
                select new StockResponse(p.Id, p.Sku, w.Id, w.Code, s.Quantity))
            .ToPagedAsync(page, pageSize, ct);
    }

    /// <summary>R7 : produits dont le stock total (tous entrepôts) est inférieur ou égal au seuil.</summary>
    public Task<PagedResult<LowStockResponse>> LowStockAsync(int? page, int? pageSize, CancellationToken ct) =>
        db.Products.AsNoTracking()
            .Select(p => new
            {
                p.Id,
                p.Sku,
                p.Name,
                p.LowStockThreshold,
                Total = db.StockLevels.Where(s => s.ProductId == p.Id).Sum(s => (int?)s.Quantity) ?? 0,
            })
            .Where(x => x.Total <= x.LowStockThreshold)
            .OrderBy(x => x.Id)
            .Select(x => new LowStockResponse(x.Id, x.Sku, x.Name, x.Total, x.LowStockThreshold))
            .ToPagedAsync(page, pageSize, ct);
}