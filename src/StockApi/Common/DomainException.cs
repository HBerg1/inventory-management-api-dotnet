using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace StockApi.Common;

/// <summary>Erreur métier ou de requête, convertie en ProblemDetails avec le statut indiqué.</summary>
public class DomainException(int status, string title, string? detail = null) : Exception(detail ?? title)
{
    public int Status { get; } = status;
    public string Title { get; } = title;
    public string? Detail { get; } = detail;

    public static DomainException NotFound(string what) =>
        new(StatusCodes.Status404NotFound, "Ressource introuvable", $"{what} introuvable.");

    public static DomainException Conflict(string title, string? detail = null) =>
        new(StatusCodes.Status409Conflict, title, detail);
}

public class DomainExceptionHandler(IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is not DomainException ex)
        {
            return false;
        }

        context.Response.StatusCode = ex.Status;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails { Status = ex.Status, Title = ex.Title, Detail = ex.Detail },
        });
    }
}