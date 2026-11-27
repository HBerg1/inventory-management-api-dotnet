using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using StockApi.Common;
using StockApi.Data;
using StockApi.Domain;

namespace StockApi.Tests;

public class PagingTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Invalid_paging_is_rejected(int page, int pageSize)
    {
        var ex = Assert.Throws<DomainException>(() => Paging.Validate(page, pageSize));

        Assert.Equal(400, ex.Status);
    }

    [Fact]
    public void Missing_paging_uses_defaults()
    {
        Assert.Equal((1, 20), Paging.Validate(null, null));
    }

    [Fact]
    public async Task Pages_return_the_right_slice_and_total()
    {
        _ = factory.Server;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Products.AddRange(Enumerable.Range(1, 5).Select(i => new Product { Sku = $"P{i}", Name = $"Produit {i}" }));
        await db.SaveChangesAsync();

        var result = await db.Products.OrderBy(p => p.Id).ToPagedAsync(2, 2, CancellationToken.None);

        Assert.Equal(5, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal("P3", result.Items[0].Sku);
        Assert.Equal(2, result.Page);
    }
}