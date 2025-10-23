using Serilog.Core;
using Serilog.Events;

namespace consumer.Observability.Logging;

/// <summary>
/// Wraps a target sub-logger and forwards a cloned LogEvent with selected properties removed.
/// Use this to strip duplicates/noise before a specific sink or sink pipeline.
/// </summary>
public sealed class PropertyStrippingSink : ILogEventSink, IDisposable
{
    private readonly Serilog.ILogger _inner;
    private readonly Func<string, bool> _shouldStrip;

    /// <param name="inner">
    /// A sub-logger (e.g., new LoggerConfiguration().WriteTo.Console(...).CreateLogger()) that will receive filtered events.
    /// </param>
    /// <param name="propertyNames">Exact property names to remove (case-insensitive).</param>
    /// <param name="namePrefixes">Optional prefixes to remove (case-insensitive). E.g., "http." will drop http.* keys.</param>
    /// <param name="comparison">StringComparison used for matching (default OrdinalIgnoreCase).</param>
    public PropertyStrippingSink(
        Serilog.ILogger inner,
        IEnumerable<string>? propertyNames = null,
        IEnumerable<string>? namePrefixes = null,
        StringComparison comparison = StringComparison.OrdinalIgnoreCase)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));

        var nameSet = new HashSet<string>((propertyNames ?? Enumerable.Empty<string>()), StringComparer.FromComparison(comparison));
        var prefixes = (namePrefixes ?? Enumerable.Empty<string>()).ToArray();

        _shouldStrip = name =>
            nameSet.Contains(name) ||
            prefixes.Any(p => name.StartsWith(p, comparison));
    }

    public void Emit(LogEvent logEvent)
    {
        if (logEvent == null) return;

        // Copy properties except those to be stripped
        var filteredProps = new List<LogEventProperty>(logEvent.Properties.Count);
        foreach (var kv in logEvent.Properties)
        {
            if (!_shouldStrip(kv.Key))
            {
                // Reuse the value; values are immutable and safe to share
                filteredProps.Add(new LogEventProperty(kv.Key, kv.Value));
            }
        }

        // Clone event with filtered properties
        var clone = new LogEvent(
            logEvent.Timestamp,
            logEvent.Level,
            logEvent.Exception,
            logEvent.MessageTemplate,
            filteredProps);

        _inner.Write(clone);
    }

    public void Dispose()
    {
        ( _inner as IDisposable )?.Dispose();
    }
}
