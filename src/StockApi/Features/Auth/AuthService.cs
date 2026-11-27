using System.Security.Claims;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Features.Auth;

public class AuthService(
    AppDbContext db, IPasswordHasher<User> hasher, IConfiguration config, TimeProvider clock)
{
    public async Task<TokenResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username, ct);
        if (user is null
            || hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
        {
            throw new DomainException(StatusCodes.Status401Unauthorized, "Identifiants invalides");
        }

        var now = clock.GetUtcNow().UtcDateTime;
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", user.Id.ToString()),
                new Claim("name", user.Username),
                new Claim("role", user.Role),
            ]),
            Issuer = JwtSettings.Issuer,
            Audience = JwtSettings.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now.Add(JwtSettings.Lifetime),
            SigningCredentials = new SigningCredentials(JwtSettings.SigningKey(config), SecurityAlgorithms.HmacSha256),
        };
        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new TokenResponse(token, "Bearer", (int)JwtSettings.Lifetime.TotalSeconds);
    }

    public async Task<UserResponse> CreateUserAsync(CreateUserRequest request, CancellationToken ct)
    {
        if (request.Role is not (Roles.Admin or Roles.Reader))
        {
            throw new DomainException(
                StatusCodes.Status400BadRequest, "Rôle invalide", $"Le rôle doit être '{Roles.Admin}' ou '{Roles.Reader}'.");
        }

        if (await db.Users.AnyAsync(u => u.Username == request.Username, ct))
        {
            throw DomainException.Conflict("Utilisateur déjà existant", $"'{request.Username}' existe déjà.");
        }

        var user = new User { Username = request.Username, PasswordHash = "", Role = request.Role };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            throw DomainException.Conflict("Utilisateur déjà existant");
        }

        return new UserResponse(user.Id, user.Username, user.Role);
    }

    /// <summary>Crée le premier admin depuis ADMIN_USERNAME / ADMIN_PASSWORD, seulement si aucun utilisateur n'existe.</summary>
    public async Task SeedAdminAsync(CancellationToken ct)
    {
        if (await db.Users.AnyAsync(ct))
        {
            return;
        }

        var username = config["ADMIN_USERNAME"];
        var password = config["ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (password.Length < 8 || SecretChecks.IsPlaceholder(password))
        {
            throw new InvalidOperationException(
                "ADMIN_PASSWORD est trop court (8 caractères minimum) ou correspond à la valeur d'exemple.");
        }

        await CreateUserAsync(new CreateUserRequest(username, password, Roles.Admin), ct);
    }
}