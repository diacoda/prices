namespace consumer.Observability;

public static class StandardTags
{
    // Service identity
    public const string ServiceName    = "service.name";
    public const string ServiceVersion = "service.version";

    // Trace context (your chosen output names)
    public const string TraceId        = "trace_id";
    public const string SpanId         = "span_id";
    public const string SpanName       = "span.name";
    public const string CorrelationId  = "correlation_id";

    // HTTP (flat schema)
    public static class Http
    {
        public const string Method        = "http.method";
        public const string Route         = "http.route";
        public const string Query         = "http.query";
        public const string UserAgent     = "http.user_agent";
        public const string StatusCode    = "http.status_code";
        // Optional transport extras
        public const string Scheme        = "url.scheme";
        public const string ProtocolVer   = "network.protocol.version";
        public const string Host          = "server.address";
    }

    // Durations
    public const string ElapsedMs = "elapsed_ms";

    // ---- Alias keys we *read* but don't *emit* (sources vary) ----
    // Serilog request middleware:
    public const string SrcRequestMethod = "RequestMethod";
    public const string SrcRequestPath   = "RequestPath";
    public const string SrcStatusCode    = "StatusCode";
    public const string SrcElapsed       = "Elapsed";

    // Alternative trace keys that may appear from other enrichers/formatters:
    public static readonly string[] TraceIdAliases = { TraceId, "TraceId", "@tr" };
    public static readonly string[] SpanIdAliases  = { SpanId,  "SpanId",  "@sp" };
}