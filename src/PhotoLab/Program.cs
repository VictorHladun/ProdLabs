using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using PhotoLab.Data;
using PhotoLab.Services;
using PhotoLab.Telemetry;
using Prometheus;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging (Serilog: console + rolling file) ----
// {Properties:j} prints structured properties (TraceId, PhotoId, ...) so logs can be matched with Jaeger traces
const string logTemplate = "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}";
builder.Host.UseSerilog((ctx, cfg) => cfg
    .ReadFrom.Configuration(ctx.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate: logTemplate)
    .WriteTo.File("logs/photolab-.log", rollingInterval: RollingInterval.Day, outputTemplate: logTemplate));

// ---- Services ----
builder.Services.AddControllers();

var connectionString = builder.Configuration.GetConnectionString("Default") ?? "Data Source=data/photolab.db";
builder.Services.AddDbContext<PhotoDbContext>(o => o.UseSqlite(connectionString));

var storagePath = builder.Configuration["Storage:Path"] ?? "data/files";
builder.Services.AddSingleton<IStorageService>(_ => new LocalStorageService(storagePath));
builder.Services.AddSingleton<IQueueService, ChannelQueueService>();
builder.Services.AddSingleton<IImageProcessor, ImageProcessor>();
builder.Services.AddSingleton<ITaggingService, LocalTaggingService>();
builder.Services.AddHostedService<ProcessingWorker>();

// ---- Tracing (OpenTelemetry -> OTLP -> Jaeger) ----
var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
builder.Services.AddOpenTelemetry()
    .ConfigureResource(r => r.AddService(Tracing.ServiceName))
    .WithTracing(t =>
    {
        t.AddAspNetCoreInstrumentation(o => o.Filter = ctx => ctx.Request.Path != "/metrics");
        t.AddHttpClientInstrumentation();
        t.AddSource(Tracing.ServiceName);
        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            t.AddOtlpExporter();
        }
    });

var app = builder.Build();

// ---- Database ----
Directory.CreateDirectory("data");
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<PhotoDbContext>().Database.EnsureCreated();
}

// ---- Pipeline ----
app.UseSerilogRequestLogging(o =>
    o.EnrichDiagnosticContext = (diagnosticContext, _) =>
        diagnosticContext.Set("TraceId", Activity.Current?.TraceId.ToString()));

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseRouting();
app.UseHttpMetrics();   // request rate, duration, status codes

app.MapControllers();
app.MapMetrics();       // /metrics for Prometheus
app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

// Touch the metrics class so that all photolab_* series exist from the start
AppMetrics.QueueLength.Set(0);

app.Run();

// Needed for WebApplicationFactory<Program> in integration tests
public partial class Program
{
}
