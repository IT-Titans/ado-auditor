using AdoExport.Api.Configuration;
using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Telemetry;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// With the settings as they are shipped, the service registers nothing of OpenTelemetry.
/// With an exporter, it does, and says who it is.
/// </summary>
public class TelemetryWiringTests
{
    [Test]
    public async Task TheDefaultSettingsRegisterNoExporterAndNoOpenTelemetry()
    {
        await using var factory = new TelemetryApiFactory();

        var services = factory.Services;

        services.GetRequiredService<IOptions<TelemetryConfiguration>>().Value.Exporter.Should().Be(TelemetryExporter.None);
        services.GetService<TracerProvider>().Should().BeNull("no SDK means no instrumentation listens to anything");
        services.GetService<MeterProvider>().Should().BeNull();

        // The queue for the mails runs, and nothing of OpenTelemetry does.
        var hosted = services.GetServices<IHostedService>().Select(service => service.GetType().FullName!).ToList();
        hosted.Should().Contain(typeof(MailQueue).FullName!);
        hosted.Should().NotContain(name => name.Contains("OpenTelemetry", StringComparison.Ordinal));
    }

    [Test]
    public async Task TheInstrumentsExistWithoutAnExporter()
    {
        await using var factory = new TelemetryApiFactory();

        factory.Services.GetService<AuditorTelemetry>().Should().NotBeNull();
        factory.Services.GetService<IMailQueue>().Should().BeSameAs(factory.Services.GetRequiredService<MailQueue>());
    }

    [TestCase("Console")]
    [TestCase("Otlp")]
    [TestCase("console")]
    public async Task AnExporterRegistersTracesAndMetricsWithTheNameOfTheService(string exporter)
    {
        // The endpoint is the standard setting of the exporter. Nothing listens on it, which
        // is fine: nothing is sent in this test.
        await using var factory = new TelemetryApiFactory(new Dictionary<string, string?>
        {
            ["Telemetry:Exporter"] = exporter,
            ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://127.0.0.1:1",
            ["AdoAuditor:SourceCommit"] = "0123456789abcdef0123456789abcdef01234567",
        });

        var tracerProvider = factory.Services.GetRequiredService<TracerProvider>();
        var meterProvider = factory.Services.GetRequiredService<MeterProvider>();

        foreach (var resource in new[] { tracerProvider.GetResource(), meterProvider.GetResource() })
        {
            var attributes = resource.Attributes.ToDictionary(attribute => attribute.Key, attribute => attribute.Value);

            attributes["service.name"].Should().Be("ado-auditor-backend");
            attributes["service.version"].Should().Be(AdoExport.Api.Versioning.BuildInfo.CurrentVersion);
            attributes[TelemetryExtensions.CommitAttribute].Should().Be("0123456789abcdef0123456789abcdef01234567");
        }
    }

    [Test]
    public async Task TheCommitIsLeftOutWhenTheImageDoesNotKnowIt()
    {
        await using var factory = new TelemetryApiFactory(new Dictionary<string, string?> { ["Telemetry:Exporter"] = "Console" });

        var attributes = factory.Services.GetRequiredService<TracerProvider>().GetResource().Attributes;

        attributes.Should().NotContain(attribute => attribute.Key == TelemetryExtensions.CommitAttribute);
    }

    [Test]
    public async Task AnExporterNamedByANumberThatIsNoExporterEndsTheStartInsteadOfRegisteringNothingQuietly()
    {
        await using var factory = new TelemetryApiFactory(new Dictionary<string, string?> { ["Telemetry:Exporter"] = "7" });

        FluentActions.Invoking(() => factory.Services).Should().Throw<OptionsValidationException>()
            .Which.OptionsType.Should().Be(typeof(TelemetryConfiguration));
    }

    [Test]
    public async Task AnExporterThatDoesNotExistEndsTheStart()
    {
        await using var factory = new TelemetryApiFactory(new Dictionary<string, string?> { ["Telemetry:Exporter"] = "Zipkin" });

        FluentActions.Invoking(() => factory.Services).Should().Throw<InvalidOperationException>()
            .Which.ToString().Should().Contain("Exporter");
    }
}