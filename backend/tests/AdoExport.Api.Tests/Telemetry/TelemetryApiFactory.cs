using System.Collections.Concurrent;

using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Tests.Controllers.Support;
using AdoExport.Api.Tests.Hosting;
using AdoExport.Client.AdoApi;

using FluentResults;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// Hosts the real application with the settings of a test, the mail replaced by a recorder
/// and, when an exporter is configured, a stand-in behind it that keeps what would be sent.
/// </summary>
/// <remarks>
/// The stand-in is added after the application has registered its own processors, so it
/// sees the spans the way an exporter does: after the scrubber.
/// <para>
/// The instrumentation listens to the sources of the whole process, so the spans of tests
/// running in parallel arrive here as well. A test reads only the spans of its own trace.
/// </para>
/// </remarks>
internal sealed class TelemetryApiFactory(
    Dictionary<string, string?>? settings = null,
    Action<IServiceCollection>? configureServices = null) : WebApplicationFactory<Program>
{
    private readonly StartGate _gate = new();

    public ControllerApiFactory.RecordingMailService Mail { get; } = new();

    public ConcurrentQueue<CapturedSpan> Spans { get; } = new();

    public ConcurrentQueue<CapturedMetric> Metrics { get; } = new();

    /// <summary>
    /// A <c>traceparent</c> header for a trace that belongs to the test, and its trace id.
    /// </summary>
    public static (string Header, string TraceId) NewTrace()
    {
        var traceId = Guid.NewGuid().ToString("N");

        return ($"00-{traceId}-0123456789abcdef-01", traceId);
    }

    public IReadOnlyList<CapturedSpan> SpansOf(string traceId)
        => Spans.Where(span => span.TraceId == traceId).ToList();

    /// <summary>
    /// The spans of a trace once <paramref name="ready" /> says they are all there. A server
    /// span ends after the answer has gone out, so a test that reads right after the
    /// response can be ahead of it.
    /// </summary>
    public async Task<IReadOnlyList<CapturedSpan>> SpansOfAsync(string traceId, Func<IReadOnlyList<CapturedSpan>, bool> ready)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (true)
        {
            var spans = SpansOf(traceId);
            if (ready(spans) || DateTime.UtcNow > deadline)
            {
                return spans;
            }

            await Task.Delay(10);
        }
    }

    public static bool HasServerSpan(IReadOnlyList<CapturedSpan> spans)
        => spans.Any(span => span.Source == "Microsoft.AspNetCore");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Production");

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            var all = new Dictionary<string, string?>
            {
                ["Feedback:Sender"] = "DoNotReply@example.com",
                ["Feedback:Receiver"] = "feedback@example.com",
                ["Contact:Sender"] = "DoNotReply@example.com",
                ["Contact:Receiver"] = "contact@example.com",
                ["UserConsent:Sender"] = "DoNotReply@example.com",
                ["UserConsent:Receiver"] = "consent@example.com",
                ["AuditLogs:Sender"] = "DoNotReply@example.com",
                ["AuditLogs:Receiver"] = "auditlogs@example.com",
                ["ErrorReports:Sender"] = "DoNotReply@example.com",
                ["ErrorReports:Receiver"] = "errors@example.com",
                ["AzureCommunicationService:ConnectionString"] = "endpoint=https://example.communication.azure.com/;accesskey=dGVzdA==",
                ["Caches:CacheExpiry"] = "00:30:00",
                ["RateLimiting:Enabled"] = "false",
            };

            foreach (var (key, value) in settings ?? [])
            {
                all[key] = value;
            }

            configuration.AddInMemoryCollection(all);
        });

        foreach (var (key, value) in settings ?? [])
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(services =>
        {
            _gate.Register(services);

            services.RemoveAll<ISendMailService>();
            services.AddSingleton<ISendMailService>(Mail);

            // Nobody should read the console of the test run, and nothing should leave it.
            if (ExporterIsConfigured())
            {
                services.Configure<ConsoleExporterOptions>(options => options.Targets = ConsoleExporterOutputTargets.Debug);

                services.ConfigureOpenTelemetryTracerProvider((_, tracing) => tracing.AddProcessor(new CaptureProcessor(Spans)));
                services.ConfigureOpenTelemetryMeterProvider((_, metrics) => metrics.AddReader(
                    new BaseExportingMetricReader(new CaptureMetricExporter(Metrics))));
            }

            configureServices?.Invoke(services);
        });
    }

    // Some tests expect the start to fail, and the gate makes them see why.
    protected override IHost CreateHost(IHostBuilder builder) => _gate.Start(builder);

    private bool ExporterIsConfigured()
        => settings?.GetValueOrDefault("Telemetry:Exporter") is "Console" or "Otlp";

    /// <summary>
    /// Routes the calls to Azure DevOps of the application to <paramref name="fake" />.
    /// </summary>
    public static Action<IServiceCollection> RoutedTo(FakeAzureDevOps fake) => services => services
        .AddHttpClient(AdoApiClient.HttpClientName)
        .AddHttpMessageHandler(() => new FakeAzureDevOps.RedirectHandler(fake.Address));
}

internal static class MailQueueTestExtensions
{
    /// <summary>
    /// Returns once every mail queued so far has been handled. The queue works in order, so
    /// a mail queued now is handled last.
    /// </summary>
    public static async Task FlushMailQueueAsync(this WebApplicationFactory<Program> factory)
    {
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        factory.Services.GetRequiredService<IMailQueue>().TryEnqueue(
            MailKind.AuditMetrics,
            () =>
            {
                reached.SetResult();

                return Task.FromResult(Result.Ok());
            }).Should().BeTrue();

        await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }
}