using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Caching.Memory;
using consumer.Models;
using consumer.Infrastructure;
using consumer.SharedKernel.Domain.Events;
using consumer.Observability.Tracing;
using consumer.Observability;

namespace consumer.Services
{
    public class PriceService
    {
        private ActivitySource _activitySource;
        private Meter _meter;
        // ---- Counters ----
        private readonly Counter<long> price_requests_counter;

        private readonly Counter<long> price_cache_hits_counter;

        private readonly Counter<long> price_store_hits_counter;

        private readonly Counter<long> price_provider_calls_counter;

        private readonly Counter<long> price_provider_errors_counter;

        private readonly Counter<long> price_changed_count_counter;

        private readonly Histogram<double> _lookupLatency;

        private readonly Histogram<double> _providerLatency;

        private readonly IMemoryCache _cache;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly InMemoryPriceStore _store;
        private readonly ILogger<PriceService> _logger;

        private static bool _gaugeRegistered;

        public PriceService(
            IMemoryCache cache,
            IHttpClientFactory httpClientFactory,
            InMemoryPriceStore store,
            ActivitySource activitySource,
            Meter meter,
            ILogger<PriceService> logger)
        {
            _cache = cache;
            _httpClientFactory = httpClientFactory;
            _store = store;
            _activitySource = activitySource;
            _meter = meter;
            _logger = logger;

            price_requests_counter = _meter.CreateCounter<long>("price_requests");
            price_cache_hits_counter = _meter.CreateCounter<long>("price_cache_hits");
            price_store_hits_counter = _meter.CreateCounter<long>("price_store_hits");
            price_provider_calls_counter = _meter.CreateCounter<long>("price_provider_calls");
            price_provider_errors_counter = _meter.CreateCounter<long>("price_provider_errors");
            price_changed_count_counter = _meter.CreateCounter<long>("price_changed_count");
            _lookupLatency = _meter.CreateHistogram<double>("price_lookup_duration_seconds");
            _providerLatency = _meter.CreateHistogram<double>("price_provider_duration_seconds");

            // Observable gauge (service-level)            
            if (!_gaugeRegistered)
            {
                _ = _meter.CreateObservableGauge(
                    name: "price_store_entries",
                    observeValue: () => new Measurement<long>(_store.Count),
                    description: "Number of entries in the backing store"
                );
                _gaugeRegistered = true;
            }
        }

        public async Task<decimal> GetPriceAsync(string symbol, DateTime date, CancellationToken ct = default)
        {
            var key = $"{symbol}_{date:yyyyMMdd}";
            price_requests_counter.Add(1);

            var swAll = Stopwatch.StartNew();
            using var activity = _activitySource.StartActivity("PriceService.GetPrice", ActivityKind.Internal);
            activity?.SetTag(StandardTags.SpanName, "PriceService.GetPrice");
            activity?.SetTag("app.symbol", symbol);
            activity?.SetTag("app.date", date.ToString("O"));

            // 1) cache
            if (_cache.TryGetValue(key, out decimal cachedPrice))
            {
                price_cache_hits_counter.Add(1);
                activity?.SetTag("app.cache.hit", true);
                PriceServiceLogs.CacheHit(_logger, key);

                swAll.Stop();
                _lookupLatency.Record(swAll.Elapsed.TotalSeconds);
                return cachedPrice;
            }

            // 2) store
            if (_store.TryGetPrice(key, out decimal storePrice))
            {
                price_store_hits_counter.Add(1);
                activity?.SetTag("app.store.hit", true);
                PriceServiceLogs.StoreHit(_logger, key);

                _cache.Set(key, storePrice, TimeSpan.FromMinutes(10));
                PriceServiceLogs.CacheSet(_logger, key, 10);

                swAll.Stop();
                _lookupLatency.Record(swAll.Elapsed.TotalSeconds);
                return storePrice;
            }

            PriceServiceLogs.ProviderCallStart(_logger, symbol, date);
            var swProvider = Stopwatch.StartNew();
            price_provider_calls_counter.Add(1);

            try
            {
                var client = _httpClientFactory.CreateClient("PriceProvider");

                var response = await client.GetFromJsonAsync<PriceResponse>(
                    $"api/price?symbol={Uri.EscapeDataString(symbol)}&date={date:yyyy-MM-dd}",
                    ct);

                swProvider.Stop();
                _providerLatency.Record(swProvider.Elapsed.TotalSeconds);

                if (response is null)
                {
                    activity?.SetTag("app.provider.result", "not_found");
                    PriceServiceLogs.ProviderNotFound(_logger, symbol, date);
                    throw new InvalidOperationException("Price not found");
                }

                // Change detection/event
                if (_store.TryGetPrice(key, out var old))
                {
                    if (old != response.Price)
                    {
                        price_changed_count_counter.Add(1);
                        PriceServiceLogs.PriceChanged(_logger, symbol, date, old, response.Price);
                        activity?.AddEvent(new ActivityEvent("price.changed",
                            tags: new ActivityTagsCollection
                            {
                                ["symbol"] = symbol,
                                ["date"] = date.ToString("O"),
                                ["old"] = (double)old,
                                ["new"] = (double)response.Price
                            }));
                        DomainEventDispatcher.Dispatch(new PriceChangedEvent(symbol, date, old, response.Price));
                    }
                }
                else
                {
                    price_changed_count_counter.Add(1);
                    PriceServiceLogs.PriceChanged(_logger, symbol, date, 0.0m, response.Price);
                    DomainEventDispatcher.Dispatch(new PriceChangedEvent(symbol, date, 0.0m, response.Price));
                }

                _store.SetPrice(key, response.Price);
                _cache.Set(key, response.Price, TimeSpan.FromMinutes(1));
                PriceServiceLogs.CacheSet(_logger, key, 1);

                activity?.SetTag("app.provider.result", "success");
                PriceServiceLogs.ProviderCallSuccess(_logger, symbol, date, response.Price);

                swAll.Stop();
                _lookupLatency.Record(swAll.Elapsed.TotalSeconds);
                return response.Price;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                swProvider.Stop();
                _providerLatency.Record(swProvider.Elapsed.TotalSeconds);
                activity?.SetTag("app.provider.result", "cancelled");
                throw;
            }
            catch (Exception ex)
            {
                swProvider.Stop();
                _providerLatency.Record(swProvider.Elapsed.TotalSeconds);
                price_provider_errors_counter.Add(1);
                activity?.SetTag("app.provider.result", "error");
                PriceServiceLogs.ProviderCallFailed(_logger, symbol, date, ex.Message);
                throw;
            }
            finally
            {
                if (swAll.IsRunning)
                {
                    swAll.Stop();
                    _lookupLatency.Record(swAll.Elapsed.TotalSeconds);
                }
            }
        }
    }
}
