namespace StockApi.Features.Auth;

/// <summary>Refuse les valeurs d'exemple de .env.example : elles sont publiques, donc inutilisables comme secret.</summary>
public static class SecretChecks
{
    private const string PlaceholderPrefix = "change-me";

    public static bool IsPlaceholder(string? value) =>
        value is not null && value.StartsWith(PlaceholderPrefix, StringComparison.OrdinalIgnoreCase);
}