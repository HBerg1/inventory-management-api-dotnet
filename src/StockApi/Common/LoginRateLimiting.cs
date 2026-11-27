using System.Threading.RateLimiting;

using Microsoft.AspNetCore.RateLimiting;

namespace StockApi.Common;

/// <summary>Limite les tentatives de connexion par adresse IP (réglable avec RateLimit:LoginPerMinute, 5 par défaut).</summary>
public static class LoginRateLimiting
{
    public const string PolicyName = "login";
    public const int DefaultAttemptsPerMinute = 5;

    public static IServiceCollection AddLoginRateLimiting(this IServiceCollection services) =>
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (context, _) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
                }

                return ValueTask.CompletedTask;
            };
            options.AddPolicy(PolicyName, context =>
            {
                var limit = context.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("RateLimit:LoginPerMinute", DefaultAttemptsPerMinute);
                var client = context.Connection.RemoteIpAddress?.ToString() ?? "inconnu";
                return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = limit,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                });
            });
        });
}