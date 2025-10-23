using System.Globalization;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Formatting.Json;

namespace consumer.Observability.Logging
{
    /// <summary>
    /// Emits clean JSON with OTel-style HTTP keys and no duplicates,
    /// while preserving your domain properties (e.g., Symbol, Date).
    /// </summary>
    public sealed class CleanHttpJsonFormatter : ITextFormatter
    {
        private static readonly JsonValueFormatter ValueFormatter = new JsonValueFormatter(typeTagName: null);

        // Skip keys we remap or don't want in the final JSON
        //If you later:turn IncludeTags=true, add back "Attributes",
        // turn IncludeOperationName=true, add back "OperationName",
        // start setting http.query_string again, re‑add it or switch your mapping back to http.query.

        // Everything else in the list is essential to prevent doubles with the canonical fields you’re already writing (http.*, elapsed_ms, trace_id, span_id, service.*).
        private static readonly HashSet<string> SuppressedKeys = new(StringComparer.OrdinalIgnoreCase)
        {
            // Serilog request-logging props we replace with canonical http.* + elapsed_ms
            "RequestMethod", "RequestPath", "StatusCode", "Elapsed",

            // Trace/span identifiers (we output canonical trace_id/span_id once)
            "trace_id", "span_id", "TraceId", "SpanId", "@tr", "@sp",

            // http.* that we already project explicitly via the Activity→http enricher
            "http.method", "http.route", "http.status_code", "http.user_agent", "http.query",

            // our canonical duration field
            "elapsed_ms",

            // service identity (we write these once at the top)
            "service.name", "service.version",
        };

        public void Format(LogEvent logEvent, TextWriter output)
        {
            if (logEvent is null) throw new ArgumentNullException(nameof(logEvent));
            if (output is null) throw new ArgumentNullException(nameof(output));

            output.Write('{');

            var first = true;

            // Envelope
            WriteProperty("Timestamp", logEvent.Timestamp.ToString("O", CultureInfo.InvariantCulture));
            WriteProperty("Level", logEvent.Level.ToString());

            var rendered = logEvent.RenderMessage(CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(rendered))
                WriteProperty("Message", rendered);

            if (logEvent.Exception is not null)
                WriteProperty("Exception", logEvent.Exception.ToString());

            // Service metadata (if enriched globally)
            TryCopyScalar("service.name");
            TryCopyScalar("service.version");

            // http.* — prefer http.* keys if present, else map from the middleware defaults
            WriteIfAny("http.method", GetFirstString("http.method", "RequestMethod"));
            WriteIfAny("http.route",  GetFirstString("http.route",  "RequestPath"));
            WriteIfAny("http.user_agent", GetFirstString("http.user_agent", "UserAgent", "RequestHeadersUserAgent"));
            WriteIfAny("http.query", GetFirstString("http.query", "http.query_string", "QueryString"));

            // http.status_code (int)
            var sc = GetFirstScalar<int>("http.status_code", "StatusCode");
            if (sc.found) WriteRawNumber("http.status_code", sc.value);

            // elapsed_ms (double, ms) — maps from Serilog's Elapsed
            var elapsed = GetFirstScalar<double>("elapsed_ms", "Elapsed");
            if (elapsed.found) WriteRawNumber("elapsed_ms", Math.Round(elapsed.value, 4));

            // trace/span ids — support a few common property names
            WriteIfAny("trace_id", GetFirstString("trace_id", "TraceId", "@tr"));
            WriteIfAny("span_id",  GetFirstString("span_id",  "SpanId",  "@sp"));

            // Optional mapping for operation name if your enricher adds it (you can remove if not needed)
            WriteIfAny("span.name", GetFirstString("OperationName", "span.name"));

            // Write remaining properties (keeps your domain fields like Symbol, Date)
            foreach (var (name, value) in logEvent.Properties)
            {
                if (SuppressedKeys.Contains(name)) continue;
                if (string.Equals(name, "Renderings", StringComparison.OrdinalIgnoreCase)) continue;

                WriteCommaIfNeeded();
                WriteJsonString(name);
                output.Write(':');
                ValueFormatter.Format(value, output);
            }

            output.WriteLine('}');
            return;

            // -------- local helpers (can close over 'output' safely) --------

            void WriteCommaIfNeeded()
            {
                if (!first) output.Write(',');
                first = false;
            }

            void WriteProperty(string name, string value)
            {
                WriteCommaIfNeeded();
                WriteJsonString(name);
                output.Write(':');
                WriteJsonString(value);
            }

            void WriteIfAny(string name, string? value)
            {
                if (!string.IsNullOrEmpty(value))
                    WriteProperty(name, value!);
            }

            void WriteRawNumber(string name, double number)
            {
                WriteCommaIfNeeded();
                WriteJsonString(name);
                output.Write(':');
                output.Write(number.ToString("G", CultureInfo.InvariantCulture));
            }

            void TryCopyScalar(string name)
            {
                var s = GetFirstString(name);
                if (!string.IsNullOrEmpty(s))
                    WriteProperty(name, s!);
            }

            string? GetFirstString(params string[] keys)
            {
                foreach (var k in keys)
                {
                    if (logEvent.Properties.TryGetValue(k, out var v) &&
                        v is ScalarValue sv && sv.Value is not null)
                        return sv.Value.ToString();
                }
                return null;
            }

            (bool found, T value) GetFirstScalar<T>(params string[] keys)
            {
                foreach (var k in keys)
                {
                    if (logEvent.Properties.TryGetValue(k, out var v) &&
                        v is ScalarValue sv && sv.Value is T typed)
                        return (true, typed);
                }
                return (false, default!);
            }

            void WriteJsonString(string s)
            {
                output.Write('"');
                foreach (var ch in s)
                {
                    switch (ch)
                    {
                        case '\\': output.Write(@"\\"); break;
                        case '"':  output.Write("\\\""); break;
                        case '\b': output.Write(@"\b"); break;
                        case '\f': output.Write(@"\f"); break;
                        case '\n': output.Write(@"\n"); break;
                        case '\r': output.Write(@"\r"); break;
                        case '\t': output.Write(@"\t"); break;
                        default:
                            if (char.IsControl(ch))
                                output.Write("\\u" + ((int)ch).ToString("x4"));
                            else
                                output.Write(ch);
                            break;
                    }
                }
                output.Write('"');
            }
        }
    }
}
