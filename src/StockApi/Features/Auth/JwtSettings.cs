using System.Security.Claims;
using System.Text;

using Microsoft.IdentityModel.Tokens;

namespace StockApi.Features.Auth;

public static class JwtSettings
{
    public const string Issuer = "inventory-management-api-dotnet";
    public const string Audience = "inventory-management-api-dotnet";
    public const string AdminOnlyPolicy = "AdminOnly";
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(60);

    /// <summary>Clé HS256 lue dans JWT_KEY : 32 caractères minimum, valeur d'exemple refusée.</summary>
    public static SymmetricSecurityKey SigningKey(IConfiguration config)
    {
        var key = config["JWT_KEY"];
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException("JWT_KEY est absente ou trop courte (32 caractères minimum).");
        }

        if (SecretChecks.IsPlaceholder(key))
        {
            throw new InvalidOperationException("JWT_KEY est la valeur d'exemple : générez une clé aléatoire.");
        }

        return new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
    }

    public static int GetUserId(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirst("sub")?.Value ?? throw new InvalidOperationException("Claim 'sub' absent."));
}