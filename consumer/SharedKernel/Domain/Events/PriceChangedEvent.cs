
namespace consumer.SharedKernel.Domain.Events
{
    public class PriceChangedEvent
    {
        public string Symbol { get; }
        public DateTime Date { get; }
        public decimal OldPrice { get; }
        public decimal NewPrice { get; }

        public PriceChangedEvent(string symbol, DateTime date, decimal oldPrice, decimal newPrice)
        {
            Symbol = symbol;
            Date = date;
            OldPrice = oldPrice;
            NewPrice = newPrice;
        }
    }
}
