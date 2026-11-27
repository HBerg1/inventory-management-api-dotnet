namespace StockApi.Domain;

public static class Roles
{
    public const string Admin = "admin";
    public const string Reader = "lecteur";
}

public class User
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string PasswordHash { get; set; }
    public required string Role { get; set; }
}