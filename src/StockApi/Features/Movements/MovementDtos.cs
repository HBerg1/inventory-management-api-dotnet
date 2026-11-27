using System.ComponentModel.DataAnnotations;

using StockApi.Domain;

namespace StockApi.Features.Movements;

/// <summary>
/// in : WarehouseId reçoit le stock. out : WarehouseId est la source.
/// transfer : WarehouseId est la source, ToWarehouseId la destination.
/// </summary>
public record MovementRequest(
    MovementType Type,
    int ProductId,
    int WarehouseId,
    int? ToWarehouseId,
    [Range(1, MovementLimits.MaxQuantity)] int Quantity);

public record MovementResponse(
    int Id,
    MovementType Type,
    int ProductId,
    int? FromWarehouseId,
    int? ToWarehouseId,
    int Quantity,
    DateTime CreatedAt,
    int CreatedByUserId);

public static class MovementLimits
{
    public const int MaxQuantity = 1_000_000;
}