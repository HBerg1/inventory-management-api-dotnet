namespace StockApi.Domain;

public enum MovementType
{
    In,
    Out,
    Transfer,
}

public class Movement
{
    public int Id { get; set; }
    public MovementType Type { get; set; }
    public int ProductId { get; set; }
    public int? FromWarehouseId { get; set; }
    public int? ToWarehouseId { get; set; }
    public int Quantity { get; set; }
    public DateTime CreatedAt { get; set; }
    public int CreatedByUserId { get; set; }
}