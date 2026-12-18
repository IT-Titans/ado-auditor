using System.Collections.Concurrent;

using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// One data point of a metric as the SDK hands it to an exporter.
/// </summary>
internal sealed record CapturedMetric(string Name, IReadOnlyDictionary<string, string?> Tags, IReadOnlyList<double> BucketBounds);

internal sealed class CaptureMetricExporter(ConcurrentQueue<CapturedMetric> sink) : BaseExporter<Metric>
{
    public override ExportResult Export(in Batch<Metric> batch)
    {
        foreach (var metric in batch)
        {
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var tags = new Dictionary<string, string?>();
                foreach (var tag in point.Tags)
                {
                    tags[tag.Key] = tag.Value?.ToString();
                }

                var bounds = new List<double>();
                if (metric.MetricType == MetricType.Histogram)
                {
                    foreach (var bucket in point.GetHistogramBuckets())
                    {
                        bounds.Add(bucket.ExplicitBound);
                    }
                }

                sink.Enqueue(new CapturedMetric(metric.Name, tags, bounds));
            }
        }

        return ExportResult.Success;
    }
}