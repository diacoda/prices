// Program.cs
using consumer.Infrastructure;
using consumer.Observability;
using consumer.Observability.Logging;
using consumer.Services;
using consumer.SharedKernel.Application.EventHandlers;
using consumer.SharedKernel.Domain.Events;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Enrichers.Span;
using Serilog.Events;
using System.Diagnostics;
using System.Diagnostics.Metrics;


var configuration = new ConfigurationBuilder()
    .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true)
    .Build();

var serviceName = configuration["Logging:ServiceName"] ?? "unknown.service";
var serviceVersion = configuration["Logging:ServiceVersion"] ?? "0.0.0";
var logPath = configuration["Logging:LogPath"] ?? "../Logs/log-.json";

Activity.DefaultIdFormat = ActivityIdFormat.W3C;
Activity.ForceDefaultIdFormat = true;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
    .MinimumLevel.Override("System", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithEnvironmentName()
    .Enrich.WithMachineName()
    .Enrich.WithProcessId()
    .Enrich.WithThreadId()
    .Enrich.WithSpan()
    .Enrich.WithProperty(StandardTags.ServiceName, serviceName)
    .Enrich.WithProperty(StandardTags.ServiceVersion, serviceVersion)
    .Enrich.With(new ActivityHttpEnricher(
        new ActivityHttpEnricherOptions
        {
            OverwriteExisting = true // enable if you want this enricher to win
        }))
    .WriteTo.Console(new CleanHttpJsonFormatter())
    .WriteTo.File(new CleanHttpJsonFormatter(), logPath, rollingInterval: RollingInterval.Day)
    .CreateLogger();

try
{
    Log.Information("Starting up");

    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    builder.Services.AddOpenTelemetry()
        .ConfigureResource(r => r
            .AddService(serviceName: serviceName, serviceVersion: serviceVersion)
            .AddAttributes([
                new("deployment.environment", builder.Environment.EnvironmentName)
            ]))
        .WithTracing(t => t
            .AddSource(serviceName, serviceVersion)
            .AddAspNetCoreInstrumentation(o =>
            {
                o.RecordException = true;
                o.Filter = ctx =>
                {
                    var path = ctx.Request.Path;
                    return !path.StartsWithSegments("/metrics");
                };
                o.EnrichWithHttpRequest = (activity, request) =>
                {
                    activity?.SetTag("http.route", request.Path.Value);
                };
            })
            .AddHttpClientInstrumentation()
            .AddConsoleExporter() // keep console exporter for easy local verification
            .AddOtlpExporter())
        .WithMetrics(m => m
            .AddMeter(serviceName, serviceVersion)
            .AddAspNetCoreInstrumentation()
            .AddHttpClientInstrumentation()
            // Align latency histograms to seconds and set practical buckets (5ms..2s)
            .AddView("price_lookup_duration_seconds", new ExplicitBucketHistogramConfiguration
            {
                Boundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1.0, 2.0]
            })
            .AddView("price_provider_duration_seconds", new ExplicitBucketHistogramConfiguration
            {
                Boundaries = [0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1.0, 2.0]
            })
            .AddOtlpExporter()
            .AddPrometheusExporter()
            .AddConsoleExporter());

    var activitySource = new ActivitySource(serviceName, serviceVersion);
    var meter = new Meter(serviceName, serviceVersion);

    builder.Services.AddSingleton(activitySource);
    builder.Services.AddSingleton(meter);

    builder.Services.AddMemoryCache();

    builder.Services.AddHttpClient();
    var priceProviderUrl = builder.Configuration["PriceProviderUrl"];
    if (string.IsNullOrWhiteSpace(priceProviderUrl))
    {
        priceProviderUrl = "http://localhost:5012/";
        Log.Warning("PriceProviderUrl not set. Using default: {Url}", priceProviderUrl);
    }
    builder.Services.AddHttpClient("PriceProvider", client =>
    {
        client.BaseAddress = new Uri(priceProviderUrl);
    });

    builder.Services.AddSingleton<InMemoryPriceStore>();
    builder.Services.AddScoped<PriceService>();
    DomainEventDispatcher.RegisterHandler<PriceChangedEvent>(LogPriceChangedHandler.Handle);

    builder.Services.AddControllers();
    builder.Services.AddOpenApi();

    var app = builder.Build();

    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (httpContext, elapsed, ex) =>
            ex != null || httpContext.Response.StatusCode >= 500
                ? LogEventLevel.Error
                : LogEventLevel.Information;

        options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
        {
            diagnosticContext.Set(StandardTags.ServiceName, serviceName);
            diagnosticContext.Set(StandardTags.ServiceVersion, serviceVersion);
        };
    });

    app.UseHttpsRedirection();

    app.UseOpenTelemetryPrometheusScrapingEndpoint();

    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.UseSwaggerUi(o => o.DocumentPath = "/openapi/v1.json");
    }

    app.MapControllers();
    app.Run();
}
catch (Exception ex)
{
    Log.Fatal(ex, "Application terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}