using Microsoft.AspNetCore.RateLimiting;

using StockApi.Common;

namespace StockApi.Features.Auth;

public static class AuthEndpoints
{
    public static void MapAuth(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", (LoginRequest request, AuthService svc, CancellationToken ct) =>
            svc.LoginAsync(request, ct)).WithTags("Authentification").AllowAnonymous()
            .RequireRateLimiting(LoginRateLimiting.PolicyName);

        app.MapPost("/users", async (CreateUserRequest request, AuthService svc, CancellationToken ct) =>
        {
            var created = await svc.CreateUserAsync(request, ct);
            return Results.Created($"/users/{created.Id}", created);
        }).WithTags("Authentification").RequireAuthorization(JwtSettings.AdminOnlyPolicy);
    }
}