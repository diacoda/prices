using consumer.SharedKernel.Domain.Events;

namespace consumer.SharedKernel.Application.EventHandlers
{
    public class LogPriceChangedHandler
    {
        public static void Handle(PriceChangedEvent evt)
        {
            Console.WriteLine($"Price changed for {evt.Symbol} on {evt.Date:yyyy-MM-dd}: {evt.OldPrice} -> {evt.NewPrice}");
        }
    }
}
