using System.Collections.Concurrent;

namespace consumer.Infrastructure;

public class InMemoryPriceStore
{
    private readonly ConcurrentDictionary<string, decimal> _prices = new();

    public bool TryGetPrice(string key, out decimal price) => _prices.TryGetValue(key, out price);

    public void SetPrice(string key, decimal price) => _prices[key] = price;

    // Add this for a low-cardinality gauge
    public int Count => _prices.Count;
}