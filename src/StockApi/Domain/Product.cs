namespace StockApi.Domain;

public class Product
{
    public int Id { get; set; }
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public int LowStockThreshold { get; set; }
}