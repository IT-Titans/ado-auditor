using System.Reflection;

using AdoExport.Api.Configuration;
using AdoExport.Api.Tests.Hosting;
using AdoExport.Client.AdoApi;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AdoExport.Api.Tests.Configuration;

/// <summary>
/// Every setting the application binds is checked when it starts. A missing or invalid
/// value ends the start with an <see cref="OptionsValidationException" /> that names the
/// settings class, and nothing else ends the process.
/// </summary>
public class StartupValidationTests
{
    private static readonly Dictionary<string, string?> ValidSettings = new()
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
    };

    /// <summary>
    /// One missing or invalid value for every settings class. A null stands for a key that
    /// no source provides; the application settings file has defaults for some keys, and
    /// a null from a later source takes them away again.
    /// </summary>
    private static IEnumerable<TestCaseData> InvalidSettings()
    {
        foreach (var (section, type) in new (string, Type)[]
        {
            (FeedbackMailConfiguration.ConfigurationSectionName, typeof(FeedbackMailConfiguration)),
            (ContactMailConfiguration.ConfigurationSectionName, typeof(ContactMailConfiguration)),
            (UserConsentMailConfiguration.ConfigurationSectionName, typeof(UserConsentMailConfiguration)),
            (AuditLogsMailConfiguration.ConfigurationSectionName, typeof(AuditLogsMailConfiguration)),
            (ErrorReportsMailConfiguration.ConfigurationSectionName, typeof(ErrorReportsMailConfiguration)),
        })
        {
            yield return Case($"{section}:Receiver", null, type);
            yield return Case($"{section}:Receiver", "", type);
            yield return Case($"{section}:Sender", "not-an-address", type);
        }

        yield return Case("AzureCommunicationService:ConnectionString", null, typeof(AzureCommunicationServiceConfiguration));
        yield return Case("AzureCommunicationService:ConnectionString", "", typeof(AzureCommunicationServiceConfiguration));

        yield return Case("Caches:CacheExpiry", null, typeof(CacheConfiguration));
        yield return Case("Caches:CacheExpiry", "00:00:00", typeof(CacheConfiguration));
        yield return Case("Caches:CacheExpiry", "00:01:00", typeof(CacheConfiguration));

        yield return Case("RateLimiting:MailPermitLimit", "0", typeof(RateLimitingConfiguration));
        yield return Case("AdoApi:MaxDegreeOfParallelism", "0", typeof(AdoApiConfiguration));

        yield return Case("Telemetry:Exporter", "7", typeof(TelemetryConfiguration));

        static TestCaseData Case(string key, string? value, Type type)
            => new TestCaseData(key, value, type).SetName($"{{m}}({key} = {value ?? "(missing)"})");
    }

    /// <summary>
    /// A mail that is switched off needs no address, so a missing one is no error.
    /// </summary>
    [TestCase("AuditLogs")]
    [TestCase("ErrorReports")]
    public void ASwitchedOffMailNeedsNoAddresses(string section)
    {
        using var factory = new StartupFactory(new Dictionary<string, string?>
        {
            [$"{section}:Enabled"] = "false",
            [$"{section}:Sender"] = null,
            [$"{section}:Receiver"] = null,
        });

        FluentActions.Invoking(() => factory.Services).Should().NotThrow();
    }

    [TestCase("AuditLogs", typeof(AuditLogsMailConfiguration))]
    [TestCase("ErrorReports", typeof(ErrorReportsMailConfiguration))]
    public void AMailThatIsSwitchedOnStillNeedsItsAddresses(string section, Type optionsType)
    {
        using var factory = new StartupFactory(new Dictionary<string, string?>
        {
            [$"{section}:Enabled"] = "true",
            [$"{section}:Receiver"] = null,
        });

        FluentActions
            .Invoking(() => factory.Services)
            .Should()
            .Throw<OptionsValidationException>()
            .Which.OptionsType.Should().Be(optionsType);
    }

    [Test]
    public void TheValidSettingsStartTheApplication()
    {
        // The cases below prove nothing unless this baseline starts.
        using var factory = new StartupFactory([]);

        FluentActions.Invoking(() => factory.Services).Should().NotThrow();
    }

    [TestCaseSource(nameof(InvalidSettings))]
    public void AMissingOrInvalidSettingEndsTheStartWithAnOptionsValidationException(string key, string? value, Type optionsType)
    {
        using var factory = new StartupFactory(new Dictionary<string, string?> { [key] = value });

        FluentActions
            .Invoking(() => factory.Services)
            .Should()
            .Throw<OptionsValidationException>()
            .Which.OptionsType.Should().Be(optionsType);
    }

    [Test]
    public void EverySettingsClassOfTheApplicationHasACaseAbove()
    {
        // A class that gets bound without being added here would be validated by nobody
        // who looks at this file. Naming it is the reminder to prove that it is checked.
        var covered = InvalidSettings().Select(testCase => (Type)testCase.Arguments[2]!).ToHashSet();

        var bound = typeof(Program).Assembly
            .GetTypes()
            .Concat(typeof(AdoApiConfiguration).Assembly.GetTypes())
            .Where(type => type.GetField("ConfigurationSectionName", BindingFlags.Public | BindingFlags.Static) is { IsLiteral: true })
            .ToList();

        covered.Should().BeEquivalentTo(bound);
    }

    private sealed class StartupFactory(Dictionary<string, string?> overrides) : WebApplicationFactory<Program>
    {
        private readonly StartGate _gate = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                var settings = new Dictionary<string, string?>(ValidSettings);

                foreach (var (key, value) in overrides)
                {
                    settings[key] = value;
                }

                configuration.AddInMemoryCollection(settings);
            });

            builder.ConfigureTestServices(_gate.Register);
        }

        // The start is expected to fail here, and the gate makes the test see why.
        protected override IHost CreateHost(IHostBuilder builder) => _gate.Start(builder);
    }
}