using Microsoft.EntityFrameworkCore;

namespace StockApi.Common;

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public static class Paging
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static (int Page, int PageSize) Validate(int? page, int? pageSize)
    {
        var p = page ?? 1;
        var size = pageSize ?? DefaultPageSize;
        if (p < 1)
        {
            throw new DomainException(StatusCodes.Status400BadRequest, "Pagination invalide", "page doit être >= 1.");
        }

        if (size is < 1 or > MaxPageSize)
        {
            throw new DomainException(
                StatusCodes.Status400BadRequest, "Pagination invalide", $"pageSize doit être entre 1 et {MaxPageSize}.");
        }

        return (p, size);
    }

    public static async Task<PagedResult<T>> ToPagedAsync<T>(
        this IQueryable<T> query, int? page, int? pageSize, CancellationToken ct)
    {
        var (p, size) = Validate(page, pageSize);
        var total = await query.CountAsync(ct);
        var items = await query.Skip((p - 1) * size).Take(size).ToListAsync(ct);
        return new PagedResult<T>(items, p, size, total);
    }
}