using System.Diagnostics.Metrics;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// Records what the meters of one <see cref="IMeterFactory" /> measure.
/// </summary>
/// <remarks>
/// The tests run in parallel and every host has its own factory, so listening to the
/// factory of one host is what keeps the measurements of other tests out of the numbers.
/// </remarks>
internal sealed class MetricRecorder : IDisposable
{
    private readonly MeterListener _listener = new();

    private readonly List<RecordedMeasurement> _measurements = [];

    public MetricRecorder(IMeterFactory scope)
    {
        _listener.InstrumentPublished = (instrument, listener) =>
        {
            if (ReferenceEquals(instrument.Meter.Scope, scope))
            {
                listener.EnableMeasurementEvents(instrument);
            }
        };

        _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
        _listener.Start();
    }

    public IReadOnlyList<RecordedMeasurement> Of(string instrumentName)
    {
        lock (_measurements)
        {
            return _measurements.Where(measurement => measurement.Instrument == instrumentName).ToList();
        }
    }

    public void Dispose() => _listener.Dispose();

    private void Record(System.Diagnostics.Metrics.Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var recorded = new RecordedMeasurement(
            instrument.Name,
            value,
            tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value?.ToString()));

        lock (_measurements)
        {
            _measurements.Add(recorded);
        }
    }

    internal sealed record RecordedMeasurement(string Instrument, double Value, IReadOnlyDictionary<string, string?> Tags);
}