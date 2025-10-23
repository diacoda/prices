namespace consumer.Controllers;

internal static partial class PriceControllerLogs
{
    [LoggerMessage(1001, LogLevel.Debug, "Validating query for {Symbol} on {Date:O}")]
    public static partial void ValidatingQuery(ILogger logger, string symbol, DateTime date);

    [LoggerMessage(1002, LogLevel.Information, "Fetching price for {Symbol} on {Date:O}")]
    public static partial void FetchingPrice(ILogger logger, string symbol, DateTime date);

    [LoggerMessage(1003, LogLevel.Information, "Price fetched for {Symbol} on {Date:O}: {Price}")]
    public static partial void PriceFetched(ILogger logger, string symbol, DateTime date, decimal price);

    [LoggerMessage(1404, LogLevel.Information, "Price not found for {Symbol} on {Date:O}")]
    public static partial void PriceNotFound(ILogger logger, string symbol, DateTime date);

    [LoggerMessage(1500, LogLevel.Error, "Error fetching price for {Symbol} on {Date:O}")]
    public static partial void FetchError(ILogger logger, Exception exception, string symbol, DateTime date);
}
