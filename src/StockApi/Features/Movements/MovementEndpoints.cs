using System.Security.Claims;

using StockApi.Domain;
using StockApi.Features.Auth;

namespace StockApi.Features.Movements;

public static class MovementEndpoints
{
    public static void MapMovements(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/movements").WithTags("Mouvements").RequireAuthorization();

        group.MapPost("/", async (MovementRequest request, ClaimsPrincipal user, StockService svc, CancellationToken ct) =>
        {
            var created = await svc.RecordAsync(request, user.GetUserId(), ct);
            return Results.Json(created, statusCode: StatusCodes.Status201Created);
        }).RequireAuthorization(JwtSettings.AdminOnlyPolicy);

        group.MapGet("/", (int? productId, int? warehouseId, string? type, int? page, int? pageSize,
            MovementQueryService svc, CancellationToken ct) =>
            svc.ListAsync(productId, warehouseId, type, page, pageSize, ct));
    }
}