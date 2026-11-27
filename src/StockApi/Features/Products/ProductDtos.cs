using System.ComponentModel.DataAnnotations;

namespace StockApi.Features.Products;

public record ProductRequest(
    [Required, StringLength(64, MinimumLength = 1)] string Sku,
    [Required, StringLength(200, MinimumLength = 1)] string Name,
    [Range(0, int.MaxValue)] int LowStockThreshold);

public record ProductResponse(int Id, string Sku, string Name, int LowStockThreshold);