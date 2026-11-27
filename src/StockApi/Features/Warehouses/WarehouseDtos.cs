using System.ComponentModel.DataAnnotations;

namespace StockApi.Features.Warehouses;

public record WarehouseRequest(
    [Required, StringLength(64, MinimumLength = 1)] string Code,
    [Required, StringLength(200, MinimumLength = 1)] string Name);

public record WarehouseResponse(int Id, string Code, string Name);