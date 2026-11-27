using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;
using StockApi.Features.Auth;
using StockApi.Features.Movements;
using StockApi.Features.Products;
using StockApi.Features.Stock;
using StockApi.Features.Warehouses;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>((sp, o) =>
    o.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default") ?? "Data Source=stock.db"));

builder.Services.AddOpenApi(o => o.AddBearerSecurity());
builder.Services.AddLoginRateLimiting();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<DomainExceptionHandler>();
builder.Services.AddValidation();

builder.Services.AddScoped<ProductService>();
builder.Services.AddScoped<WarehouseService>();
builder.Services.AddScoped<StockService>();
builder.Services.AddScoped<MovementQueryService>();
builder.Services.AddScoped<StockQueryService>();
builder.Services.AddScoped<AuthService>();
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false)));
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IConfiguration>((options, config) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = JwtSettings.Issuer,
            ValidateAudience = true,
            ValidAudience = JwtSettings.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = JwtSettings.SigningKey(config),
            RoleClaimType = "role",
            NameClaimType = "name",
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(JwtSettings.AdminOnlyPolicy, policy => policy.RequireRole(Roles.Admin));
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

// Refuse de démarrer sans clé JWT valide.
_ = JwtSettings.SigningKey(app.Configuration);

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<AuthService>().SeedAdminAsync(CancellationToken.None);
}

app.MapOpenApi().AllowAnonymous();
app.UseSwaggerUI(o =>
{
    o.RoutePrefix = "swagger";
    o.SwaggerEndpoint("/openapi/v1.json", "inventory-management-api-dotnet v1");
});
app.MapAuth();
app.MapProducts();
app.MapWarehouses();
app.MapMovements();
app.MapStock();
app.MapGet("/health", () => Results.Ok(new { status = "ok" })).WithTags("Santé");

app.Run();

public partial class Program;