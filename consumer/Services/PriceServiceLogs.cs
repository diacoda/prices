// Services/PriceServiceLogs.cs
using Microsoft.Extensions.Logging;

namespace consumer.Services;

internal static partial class PriceServiceLogs
{
    [LoggerMessage(2001, LogLevel.Debug, "Cache hit for {Key}")]
    public static partial void CacheHit(ILogger logger, string key);

    [LoggerMessage(2002, LogLevel.Debug, "Store hit for {Key}")]
    public static partial void StoreHit(ILogger logger, string key);

    [LoggerMessage(2003, LogLevel.Information, "Calling price provider for {Symbol} on {Date:O}")]
    public static partial void ProviderCallStart(ILogger logger, string symbol, DateTime date);

    [LoggerMessage(2004, LogLevel.Information, "Provider returned price for {Symbol} on {Date:O}: {Price}")]
    public static partial void ProviderCallSuccess(ILogger logger, string symbol, DateTime date, decimal price);

    [LoggerMessage(2500, LogLevel.Error, "Provider call failed for {Symbol} on {Date:O}: {Reason}")]
    public static partial void ProviderCallFailed(ILogger logger, string symbol, DateTime date, string reason);

    [LoggerMessage(2101, LogLevel.Information, "Price changed for {Symbol} on {Date:O}: {OldPrice} -> {NewPrice}")]
    public static partial void PriceChanged(ILogger logger, string symbol, DateTime date, decimal oldPrice, decimal newPrice);

    [LoggerMessage(2102, LogLevel.Debug, "Cached {Key} with TTL {TtlMinutes} minute(s)")]
    public static partial void CacheSet(ILogger logger, string key, int ttlMinutes);

    [LoggerMessage(2404, LogLevel.Information, "Price not found from provider for {Symbol} on {Date:O}")]
    public static partial void ProviderNotFound(ILogger logger, string symbol, DateTime date);
}