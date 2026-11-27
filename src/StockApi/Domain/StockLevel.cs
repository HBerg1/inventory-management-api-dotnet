namespace StockApi.Domain;

public class StockLevel
{
    public int ProductId { get; set; }
    public int WarehouseId { get; set; }
    public int Quantity { get; set; }
}