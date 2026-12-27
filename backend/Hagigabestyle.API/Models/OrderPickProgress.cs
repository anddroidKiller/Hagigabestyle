namespace Hagigabestyle.API.Models;

public class OrderPickProgress
{
    public int OrderId { get; set; }
    public int ProductId { get; set; }
    public int PickedQuantity { get; set; }

    public Order Order { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
