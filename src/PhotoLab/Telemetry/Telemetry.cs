using System.Diagnostics;
using Prometheus;

namespace PhotoLab.Telemetry;

/// <summary>Shared ActivitySource for OpenTelemetry traces.</summary>
public static class Tracing
{
    public const string ServiceName = "PhotoLab";

    public static readonly ActivitySource Source = new(ServiceName);
}

/// <summary>Custom Prometheus metrics (exposed at /metrics).</summary>
public static class AppMetrics
{
    public static readonly Counter PhotosUploaded = Metrics.CreateCounter(
        "photolab_photos_uploaded_total", "Number of uploaded photos");

    public static readonly Counter ProcessingFailures = Metrics.CreateCounter(
        "photolab_processing_failures_total", "Number of failed processing jobs");

    public static readonly Gauge QueueLength = Metrics.CreateGauge(
        "photolab_queue_length", "Jobs waiting in the processing queue");

    public static readonly Histogram ProcessingSeconds = Metrics.CreateHistogram(
        "photolab_processing_seconds",
        "Time spent processing one photo",
        new HistogramConfiguration
        {
            LabelNames = new[] { "filter" },
            Buckets = Histogram.ExponentialBuckets(0.05, 2, 10)
        });
}
