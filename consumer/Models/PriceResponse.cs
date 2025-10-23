namespace consumer.Models;

public class PriceResponse
{
    public string Symbol { get; set; } = String.Empty;
    public DateTime Date { get; set; }
    public decimal Price { get; set; }
}