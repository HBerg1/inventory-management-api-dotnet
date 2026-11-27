using StockApi.Features.Auth;

namespace StockApi.Features.Warehouses;

public static class WarehouseEndpoints
{
    public static RouteGroupBuilder MapWarehouses(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/warehouses").WithTags("Entrepôts")
            .RequireAuthorization();

        group.MapGet("/", (int? page, int? pageSize, WarehouseService svc, CancellationToken ct) =>
            svc.ListAsync(page, pageSize, ct));

        group.MapGet("/{id:int}", (int id, WarehouseService svc, CancellationToken ct) =>
            svc.GetAsync(id, ct));

        group.MapPost("/", async (WarehouseRequest request, WarehouseService svc, CancellationToken ct) =>
        {
            var created = await svc.CreateAsync(request, ct);
            return Results.Created($"/warehouses/{created.Id}", created);
        }).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        group.MapPut("/{id:int}", (int id, WarehouseRequest request, WarehouseService svc, CancellationToken ct) =>
            svc.UpdateAsync(id, request, ct)).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        group.MapDelete("/{id:int}", async (int id, WarehouseService svc, CancellationToken ct) =>
        {
            await svc.DeleteAsync(id, ct);
            return Results.NoContent();
        }).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        return group;
    }
}