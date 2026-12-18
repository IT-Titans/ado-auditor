using AdoExport.Api.Configuration;
using AdoExport.Api.Health;
using AdoExport.Api.Versioning;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace AdoExport.Api.Telemetry;

internal static class TelemetryExtensions
{
    /// <summary>
    /// The attribute for the commit an image was built from, as OpenTelemetry names it.
    /// </summary>
    public const string CommitAttribute = "vcs.ref.head.revision";

    /// <summary>
    /// The name under which the backend reports itself.
    /// </summary>
    public const string ServiceName = "ado-auditor-backend";

    /// <summary>
    /// Registers the instruments and, when an exporter is configured, the OpenTelemetry SDK
    /// with the instrumentation of ASP.NET Core and of outgoing HTTP calls.
    /// </summary>
    /// <remarks>
    /// Without an exporter the SDK is not registered at all, so no instrumentation listens,
    /// no span is started for a request and the service does what it did before.
    /// </remarks>
    public static WebApplicationBuilder AddTelemetry(this WebApplicationBuilder builder)
    {
        builder
            .Services
            .AddOptionsWithFluentValidation<TelemetryConfiguration>(TelemetryConfiguration.ConfigurationSectionName)
            .AddSingleton<AuditorTelemetry>();

        // Read here and not from the options, because what is registered depends on it. A
        // value that names no exporter registers nothing; the validation refuses it at start.
        var exporter = builder
            .Configuration
            .GetSection(TelemetryConfiguration.ConfigurationSectionName)
            .Get<TelemetryConfiguration>()?.Exporter ?? TelemetryExporter.None;

        if (exporter is not (TelemetryExporter.Console or TelemetryExporter.Otlp))
        {
            return builder;
        }

        var buildInfo = BuildInfo.From(builder.Configuration);

        builder.Services
            .AddOpenTelemetry()
            .ConfigureResource(resource =>
            {
                resource.AddService(ServiceName, serviceVersion: buildInfo.Version);

                if (buildInfo.Commit is not null)
                {
                    resource.AddAttributes([new KeyValuePair<string, object>(CommitAttribute, buildInfo.Commit)]);
                }
            })
            .WithTracing(tracing =>
            {
                tracing
                    .AddSource(AuditorTelemetry.Name)
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = context => context.Request.Path.StartsWithSegments(HealthEndpoint.Path) == false;
                    })
                    .AddHttpClientInstrumentation();

                // Before the exporter, which is what makes it the last word on what leaves.
                tracing.AddProcessor(new ActivityScrubber());

                if (exporter == TelemetryExporter.Console)
                {
                    tracing.AddConsoleExporter();
                }
                else
                {
                    tracing.AddOtlpExporter();
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddMeter(AuditorTelemetry.Name)
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (exporter == TelemetryExporter.Console)
                {
                    metrics.AddConsoleExporter();
                }
                else
                {
                    metrics.AddOtlpExporter();
                }
            });

        return builder;
    }
}