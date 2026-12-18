using System.Diagnostics;

using OpenTelemetry;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// What an exporter would have been handed for one span.
/// </summary>
internal sealed record CapturedSpan(
    string Source,
    string Name,
    ActivityKind Kind,
    string TraceId,
    string SpanId,
    string ParentSpanId,
    ActivityStatusCode Status,
    IReadOnlyDictionary<string, string?> Tags,
    IReadOnlyList<CapturedEvent> Events)
{
    /// <summary>
    /// Everything on the span that is text: its name, its tags and its events. A secret that
    /// is anywhere on the span is in here.
    /// </summary>
    public IEnumerable<string> AllText()
    {
        yield return Name;

        foreach (var (key, value) in Tags)
        {
            yield return key;
            yield return value ?? string.Empty;
        }

        foreach (var captured in Events)
        {
            yield return captured.Name;

            foreach (var (key, value) in captured.Tags)
            {
                yield return key;
                yield return value ?? string.Empty;
            }
        }
    }

    public static CapturedSpan From(Activity activity) => new(
        activity.Source.Name,
        activity.DisplayName,
        activity.Kind,
        activity.TraceId.ToString(),
        activity.SpanId.ToString(),
        activity.ParentSpanId.ToString(),
        activity.Status,
        activity.TagObjects.ToDictionary(tag => tag.Key, tag => tag.Value?.ToString()),
        activity.Events
            .Select(captured => new CapturedEvent(
                captured.Name,
                captured.Tags.ToDictionary(tag => tag.Key, tag => tag.Value?.ToString())))
            .ToList());
}

internal sealed record CapturedEvent(string Name, IReadOnlyDictionary<string, string?> Tags);

/// <summary>
/// Stands where an exporter would stand, after the processors of the application.
/// </summary>
internal sealed class CaptureProcessor(System.Collections.Concurrent.ConcurrentQueue<CapturedSpan> sink) : BaseProcessor<Activity>
{
    public override void OnEnd(Activity data) => sink.Enqueue(CapturedSpan.From(data));
}