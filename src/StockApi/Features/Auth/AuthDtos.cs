using System.ComponentModel.DataAnnotations;

namespace StockApi.Features.Auth;

public record LoginRequest(
    [Required, StringLength(100)] string Username,
    [Required, StringLength(200)] string Password);

public record TokenResponse(string AccessToken, string TokenType, int ExpiresInSeconds);

public record CreateUserRequest(
    [Required, StringLength(100, MinimumLength = 3)] string Username,
    [Required, StringLength(200, MinimumLength = 8)] string Password,
    [Required] string Role);

public record UserResponse(int Id, string Username, string Role);