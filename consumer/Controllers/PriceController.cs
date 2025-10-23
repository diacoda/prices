namespace consumer.Controllers;

using System.Diagnostics;
using consumer.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Serilog;

[ApiController]
[Route("api/[controller]")]
public class PriceController : ControllerBase
{
    private readonly PriceService _priceService;
    private readonly ILogger<PriceController> _logger;
    private readonly IDiagnosticContext _diagCtx;
    public PriceController(
        PriceService priceService,
        ILogger<PriceController> logger,
        IDiagnosticContext diagCtx)
    {
        _priceService = priceService;
        _logger = logger;
        _diagCtx = diagCtx;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string symbol, [FromQuery] DateTime date, CancellationToken ct)
    {
        // Normalize/validate early
        symbol = symbol?.Trim().ToUpperInvariant() ?? string.Empty;

        // Enrich Serilog's request-completion event with business props
        _diagCtx.Set("Symbol", symbol);
        _diagCtx.Set("Date", date);

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["Symbol"] = symbol,
            ["Date"] = date
        }))
        {
            PriceControllerLogs.ValidatingQuery(_logger, symbol, date);

            if (string.IsNullOrWhiteSpace(symbol))
            {
                // Consider LogDebug/Information — it's a client validation error, not a server problem
                _logger.LogDebug("Rejected empty symbol");
                return ValidationProblem("Symbol is required.");
            }

            // Optional: record elapsed time for the business operation
            var sw = Stopwatch.StartNew();
            try
            {
                PriceControllerLogs.FetchingPrice(_logger, symbol, date);

                // Let cancellation flow to downstream http calls if any
                var price = await _priceService.GetPriceAsync(symbol, date, ct);

                // If your service returns nullable when not found:
                if (price == 0.0m)
                {
                    PriceControllerLogs.PriceNotFound(_logger, symbol, date);
                    return NotFound(new { Symbol = symbol, Date = date });
                }

                PriceControllerLogs.PriceFetched(_logger, symbol, date, price);
                return Ok(new { Symbol = symbol, Date = date, Price = price });
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                // Don’t log as error; it’s a normal cancellation
                _logger.LogInformation("Request cancelled by client.");
                return Problem(statusCode: StatusCodes.Status499ClientClosedRequest, title: "Request cancelled");
            }
            catch (Exception ex)
            {
                // If you have global exception handling, prefer rethrow.
                // Log here only if adding domain context is valuable:
                PriceControllerLogs.FetchError(_logger, ex, symbol, date);

                // Either let the global handler deal with it:
                // throw;

                // Or map to ProblemDetails if you want controller-level handling:
                return Problem(statusCode: StatusCodes.Status500InternalServerError,
                               title: "Error fetching price",
                               detail: ex.Message);
            }
            finally
            {
                sw.Stop();
                _logger.LogDebug("Price lookup completed in {ElapsedMs} ms", sw.Elapsed.TotalMilliseconds);
            }
        }
    }
}