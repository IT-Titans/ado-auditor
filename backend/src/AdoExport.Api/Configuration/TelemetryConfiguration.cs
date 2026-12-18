namespace AdoExport.Api.Configuration;

/// <summary>
/// Where the traces and metrics of the backend go.
/// </summary>
/// <remarks>
/// Where an exporter sends them is not decided here. The OTLP exporter reads
/// <c>OTEL_EXPORTER_OTLP_ENDPOINT</c>, <c>OTEL_EXPORTER_OTLP_HEADERS</c> and the other
/// standard <c>OTEL_EXPORTER_OTLP_*</c> variables itself.
/// </remarks>
public class TelemetryConfiguration
{
    public const string ConfigurationSectionName = "Telemetry";

    /// <summary>
    /// Gets or sets the exporter. The default sends nothing anywhere, which is how the
    /// service behaved before it had telemetry.
    /// </summary>
    public TelemetryExporter Exporter { get; init; } = TelemetryExporter.None;
}

/// <summary>
/// The places traces and metrics can be sent to.
/// </summary>
public enum TelemetryExporter
{
    /// <summary>
    /// No exporter. Nothing is registered with OpenTelemetry and nothing is instrumented.
    /// </summary>
    None = 0,

    /// <summary>
    /// The standard output of the process, to look at what would be sent.
    /// </summary>
    Console = 1,

    /// <summary>
    /// An OpenTelemetry collector or backend, over OTLP.
    /// </summary>
    Otlp = 2,
}