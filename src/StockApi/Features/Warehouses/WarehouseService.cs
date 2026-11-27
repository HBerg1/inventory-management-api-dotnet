using Microsoft.EntityFrameworkCore;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Features.Warehouses;

public class WarehouseService(AppDbContext db)
{
    public Task<PagedResult<WarehouseResponse>> ListAsync(int? page, int? pageSize, CancellationToken ct) =>
        db.Warehouses.AsNoTracking().OrderBy(w => w.Id)
            .Select(w => new WarehouseResponse(w.Id, w.Code, w.Name))
            .ToPagedAsync(page, pageSize, ct);

    public async Task<WarehouseResponse> GetAsync(int id, CancellationToken ct)
    {
        var warehouse = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw DomainException.NotFound("Entrepôt");
        return ToResponse(warehouse);
    }

    public async Task<WarehouseResponse> CreateAsync(WarehouseRequest request, CancellationToken ct)
    {
        await EnsureCodeIsFreeAsync(request.Code, null, ct);
        var warehouse = new Warehouse { Code = request.Code, Name = request.Name };
        db.Warehouses.Add(warehouse);
        await SaveAsync(ct);
        return ToResponse(warehouse);
    }

    public async Task<WarehouseResponse> UpdateAsync(int id, WarehouseRequest request, CancellationToken ct)
    {
        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw DomainException.NotFound("Entrepôt");
        await EnsureCodeIsFreeAsync(request.Code, id, ct);
        warehouse.Code = request.Code;
        warehouse.Name = request.Name;
        await SaveAsync(ct);
        return ToResponse(warehouse);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var warehouse = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct)
            ?? throw DomainException.NotFound("Entrepôt");
        var used = await db.Movements.AnyAsync(m => m.FromWarehouseId == id || m.ToWarehouseId == id, ct)
            || await db.StockLevels.AnyAsync(s => s.WarehouseId == id, ct);
        if (used)
        {
            throw DomainException.Conflict("Suppression impossible", "Cet entrepôt a des mouvements ou du stock.");
        }

        db.Warehouses.Remove(warehouse);
        await db.SaveChangesAsync(ct);
    }

    private async Task EnsureCodeIsFreeAsync(string code, int? ignoreId, CancellationToken ct)
    {
        if (await db.Warehouses.AnyAsync(w => w.Code == code && w.Id != ignoreId, ct))
        {
            throw DomainException.Conflict("Code déjà utilisé", $"Le code '{code}' existe déjà.");
        }
    }

    private async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw DomainException.Conflict("Code déjà utilisé");
        }
    }

    private static WarehouseResponse ToResponse(Warehouse w) => new(w.Id, w.Code, w.Name);
}