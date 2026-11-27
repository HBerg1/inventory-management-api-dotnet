using StockApi.Features.Auth;

namespace StockApi.Features.Products;

public static class ProductEndpoints
{
    public static RouteGroupBuilder MapProducts(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/products").WithTags("Produits")
            .RequireAuthorization();

        group.MapGet("/", (int? page, int? pageSize, ProductService svc, CancellationToken ct) =>
            svc.ListAsync(page, pageSize, ct));

        group.MapGet("/{id:int}", (int id, ProductService svc, CancellationToken ct) =>
            svc.GetAsync(id, ct));

        group.MapPost("/", async (ProductRequest request, ProductService svc, CancellationToken ct) =>
        {
            var created = await svc.CreateAsync(request, ct);
            return Results.Created($"/products/{created.Id}", created);
        }).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        group.MapPut("/{id:int}", (int id, ProductRequest request, ProductService svc, CancellationToken ct) =>
            svc.UpdateAsync(id, request, ct)).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        group.MapDelete("/{id:int}", async (int id, ProductService svc, CancellationToken ct) =>
        {
            await svc.DeleteAsync(id, ct);
            return Results.NoContent();
        }).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        return group;
    }
}