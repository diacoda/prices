using System.Diagnostics;
using Serilog.Core;
using Serilog.Events;

namespace consumer.Observability.Logging;

/// <summary>
/// Copies selected OpenTelemetry Activity tags onto the log event as canonical http.* properties.
/// Use this to avoid emitting the entire Attributes bag (IncludeTags=false) while still getting
/// the useful HTTP fields on every event in a request.
/// </summary>
public sealed class ActivityHttpEnricher : ILogEventEnricher
{
    private readonly ActivityHttpEnricherOptions _options;

    public ActivityHttpEnricher(ActivityHttpEnricherOptions? options = null)
        => _options = options ?? new ActivityHttpEnricherOptions();

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory pf)
    {
        var a = Activity.Current;
        if (a is null) return;

        // Helper to add only if missing (unless OverwriteExisting = true)
        void Add(string name, object? value)
        {
            if (value is null) return;

            if (!_options.OverwriteExisting && logEvent.Properties.ContainsKey(name))
                return;

            // Map primitives and strings; turn others into strings
            LogEventProperty prop = value switch
            {
                int i      => pf.CreateProperty(name, i),
                long l     => pf.CreateProperty(name, l),
                double d   => pf.CreateProperty(name, d),
                bool b     => pf.CreateProperty(name, b),
                string s   => pf.CreateProperty(name, s),
                _          => pf.CreateProperty(name, value.ToString() ?? string.Empty)
            };

            logEvent.AddPropertyIfAbsent(prop);
        }

        // Preferred http.* fields (use route if present, else fall back to path)
        var method      = GetTag(a, "http.request.method");
        var route       = GetTag(a, "http.route");                 // template if available
        var path        = GetTag(a, "url.path");                   // literal path
        var query       = GetTag(a, "url.query");
        var userAgent   = GetTag(a, "user_agent.original");
        var statusText  = GetTag(a, "http.response.status_code");

        // Write canonical names
        if (_options.IncludeMethod)        Add("http.method", method);
        if (_options.IncludeRoute)         Add("http.route",  !string.IsNullOrEmpty(route) ? route : path);
        if (_options.IncludeQuery)         Add("http.query",  query);
        if (_options.IncludeUserAgent)     Add("http.user_agent", userAgent);
        if (_options.IncludeStatusCode)
        {
            if (int.TryParse(statusText, out var statusCode))
                Add("http.status_code", statusCode);
            else if (!string.IsNullOrEmpty(statusText))
                Add("http.status_code", statusText);
        }

        // Optional extras (disabled by default)
        if (_options.IncludeScheme)
            Add("url.scheme", GetTag(a, "url.scheme"));
        if (_options.IncludeProtocolVersion)
            Add("network.protocol.version", GetTag(a, "network.protocol.version"));
        if (_options.IncludeHost)
            Add("server.address", GetTag(a, "server.address"));

        // You can add more mappings here if needed (client IP, ports, etc.)
    }

    private static string? GetTag(Activity a, string key)
    {
        // In .NET 8+ you can use Activity.TryGetTagItem for performance; ToString() is fine for logs.
        return a.GetTagItem(key)?.ToString();
    }
}

/// <summary>
/// Options for ActivityHttpEnricher.
/// </summary>
public sealed class ActivityHttpEnricherOptions
{
    /// <summary>Overwrite existing event properties with the same name (default: false).</summary>
    public bool OverwriteExisting { get; init; } = false;

    // Which fields to emit (all true by default for the core ones)
    public bool IncludeMethod { get; init; } = true;
    public bool IncludeRoute { get; init; } = true;
    public bool IncludeQuery { get; init; } = true;
    public bool IncludeUserAgent { get; init; } = true;
    public bool IncludeStatusCode { get; init; } = true;

    // Optional extras (default: false)
    public bool IncludeScheme { get; init; } = true;
    public bool IncludeProtocolVersion { get; init; } = true;
    public bool IncludeHost { get; init; } = true;
}
