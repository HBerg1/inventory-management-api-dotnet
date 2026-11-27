using Microsoft.EntityFrameworkCore;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Features.Movements;

public class MovementQueryService(AppDbContext db)
{
    public Task<PagedResult<MovementResponse>> ListAsync(
        int? productId, int? warehouseId, string? type, int? page, int? pageSize, CancellationToken ct)
    {
        MovementType? movementType = null;
        if (type is not null)
        {
            if (!Enum.TryParse<MovementType>(type, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                throw new DomainException(
                    StatusCodes.Status400BadRequest, "Type invalide", "type doit valoir in, out ou transfer.");
            }

            movementType = parsed;
        }

        var query = db.Movements.AsNoTracking().AsQueryable();
        if (productId is not null)
        {
            query = query.Where(m => m.ProductId == productId);
        }

        if (warehouseId is not null)
        {
            query = query.Where(m => m.FromWarehouseId == warehouseId || m.ToWarehouseId == warehouseId);
        }

        if (movementType is not null)
        {
            query = query.Where(m => m.Type == movementType);
        }

        return query.OrderByDescending(m => m.Id)
            .Select(m => new MovementResponse(
                m.Id, m.Type, m.ProductId, m.FromWarehouseId, m.ToWarehouseId, m.Quantity, m.CreatedAt, m.CreatedByUserId))
            .ToPagedAsync(page, pageSize, ct);
    }
}