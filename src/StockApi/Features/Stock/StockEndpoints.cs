namespace StockApi.Features.Stock;

public static class StockEndpoints
{
    public static void MapStock(this IEndpointRouteBuilder app)
    {
        app.MapGet("/stock", (int? productId, int? warehouseId, int? page, int? pageSize,
                StockQueryService svc, CancellationToken ct) =>
                svc.ListAsync(productId, warehouseId, page, pageSize, ct))
            .WithTags("Stock").RequireAuthorization();

        app.MapGet("/alerts/low-stock", (int? page, int? pageSize, StockQueryService svc, CancellationToken ct) =>
                svc.LowStockAsync(page, pageSize, ct))
            .WithTags("Stock").RequireAuthorization();
    }
}