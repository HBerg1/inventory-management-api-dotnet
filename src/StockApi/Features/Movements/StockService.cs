using Microsoft.EntityFrameworkCore;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Features.Movements;

/// <summary>
/// Règles de stock. Le stock ne devient jamais négatif (R1) : chaque retrait est un UPDATE conditionnel
/// atomique (<c>Quantity >= @q</c>), sans lecture préalable, donc sans fenêtre de concurrence (R8).
/// La contrainte CHECK en base reste le filet de sécurité.
/// </summary>
public class StockService(AppDbContext db, TimeProvider clock)
{
    public async Task<MovementResponse> RecordAsync(MovementRequest request, int userId, CancellationToken ct)
    {
        var (from, to) = ResolveWarehouses(request);
        await EnsureReferencesExistAsync(request.ProductId, from, to, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        if (from is not null)
        {
            await RemoveAsync(request.ProductId, from.Value, request.Quantity, ct);
        }

        if (to is not null)
        {
            await AddAsync(request.ProductId, to.Value, request.Quantity, ct);
        }

        var movement = new Movement
        {
            Type = request.Type,
            ProductId = request.ProductId,
            FromWarehouseId = from,
            ToWarehouseId = to,
            Quantity = request.Quantity,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
            CreatedByUserId = userId,
        };
        db.Movements.Add(movement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return ToResponse(movement);
    }

    private static (int? From, int? To) ResolveWarehouses(MovementRequest r)
    {
        switch (r.Type)
        {
            case MovementType.In when r.ToWarehouseId is null:
                return (null, r.WarehouseId);
            case MovementType.Out when r.ToWarehouseId is null:
                return (r.WarehouseId, null);
            case MovementType.Transfer when r.ToWarehouseId is null:
                throw Invalid("Un transfert exige toWarehouseId.");
            case MovementType.Transfer when r.ToWarehouseId == r.WarehouseId:
                throw Invalid("Le transfert exige deux entrepôts différents.");
            case MovementType.Transfer:
                return (r.WarehouseId, r.ToWarehouseId);
            default:
                throw Invalid("toWarehouseId n'est accepté que pour un transfert.");
        }
    }

    private async Task EnsureReferencesExistAsync(int productId, int? from, int? to, CancellationToken ct)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId, ct))
        {
            throw DomainException.NotFound("Produit");
        }

        foreach (var id in new[] { from, to }.OfType<int>())
        {
            if (!await db.Warehouses.AnyAsync(w => w.Id == id, ct))
            {
                throw DomainException.NotFound($"Entrepôt {id}");
            }
        }
    }

    private async Task RemoveAsync(int productId, int warehouseId, int quantity, CancellationToken ct)
    {
        var updated = await db.StockLevels
            .Where(s => s.ProductId == productId && s.WarehouseId == warehouseId && s.Quantity >= quantity)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.Quantity, x => x.Quantity - quantity), ct);
        if (updated == 0)
        {
            throw DomainException.Conflict("Stock insuffisant", "Le stock ne peut pas devenir négatif.");
        }
    }

    private async Task AddAsync(int productId, int warehouseId, int quantity, CancellationToken ct)
    {
        await db.Database.ExecuteSqlAsync($"""
            INSERT INTO StockLevels (ProductId, WarehouseId, Quantity)
            VALUES ({productId}, {warehouseId}, {quantity})
            ON CONFLICT (ProductId, WarehouseId) DO UPDATE SET Quantity = Quantity + {quantity}
            """, ct);
    }

    private static DomainException Invalid(string detail) =>
        new(StatusCodes.Status400BadRequest, "Mouvement invalide", detail);

    private static MovementResponse ToResponse(Movement m) =>
        new(m.Id, m.Type, m.ProductId, m.FromWarehouseId, m.ToWarehouseId, m.Quantity, m.CreatedAt, m.CreatedByUserId);
}