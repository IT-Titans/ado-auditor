using System.Diagnostics;

using AdoExport.Api.Telemetry;

using Microsoft.Extensions.DependencyInjection;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// What the scrubber leaves on a span, given the tags the instrumentation libraries put on
/// it. The tags below are the ones OpenTelemetry.Instrumentation.AspNetCore and the HTTP
/// client of .NET 10 produced when they were tried without it.
/// </summary>
public class ActivityScrubberTests
{
    private const string SourceName = "AdoAuditor.Tests.Scrubber";

    private static readonly ActivitySource Source = new(SourceName);

    private ActivityListener _listener = null!;

    [OneTimeSetUp]
    public void Listen()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == SourceName || source.Name == AuditorTelemetry.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [OneTimeTearDown]
    public void StopListening() => _listener.Dispose();

    private static Activity Start(ActivityKind kind, params (string Key, string Value)[] tags)
    {
        var activity = Source.StartActivity("span", kind)!;
        foreach (var (key, value) in tags)
        {
            activity.SetTag(key, value);
        }

        return activity;
    }

    private static Dictionary<string, object?> TagsOf(Activity activity)
        => activity.TagObjects.ToDictionary(tag => tag.Key, tag => tag.Value);

    [Test]
    public void AServerSpanLosesThePathAndTheQueryButKeepsTheRoute()
    {
        var id = Guid.NewGuid();
        using var activity = Start(
            ActivityKind.Server,
            ("http.request.method", "GET"),
            ("server.address", "backend"),
            ("server.port", "8080"),
            ("url.scheme", "https"),
            ("url.path", $"/api/audit/{id}"),
            ("url.query", "auditId=Redacted"),
            ("user_agent.original", "Mozilla/5.0"),
            ("client.address", "203.0.113.7"),
            ("network.protocol.version", "1.1"),
            ("http.route", "api/Audit/{auditId:guid}"),
            ("http.response.status_code", "200"));

        new ActivityScrubber().OnEnd(activity);

        TagsOf(activity).Keys.Should().BeEquivalentTo(
            "http.request.method",
            "server.address",
            "server.port",
            "url.scheme",
            "network.protocol.version",
            "http.route",
            "http.response.status_code");
    }

    [TestCase("https://vssps.dev.azure.com/contoso/_apis/graph/users?*", "graph")]
    [TestCase("https://vssps.dev.azure.com/contoso/_apis/graph/memberships/aad.SECRET?*", "graph")]
    [TestCase("https://vsaex.dev.azure.com/contoso/_apis/userentitlements/3f2b?*", "userentitlements")]
    [TestCase("https://vssps.dev.azure.com/contoso/_apis/tokenadmin/personalaccesstokens/aad.SECRET?*", "tokenadmin")]
    [TestCase("https://vssps.dev.azure.com/contoso/_apis/somethingnew/aad.SECRET", "other")]
    public void AClientSpanLosesTheAddressAndKeepsTheHostAndTheApiArea(string url, string area)
    {
        using var activity = Start(
            ActivityKind.Client,
            ("http.request.method", "GET"),
            ("server.address", "vssps.dev.azure.com"),
            ("server.port", "443"),
            ("url.full", url),
            ("http.response.status_code", "200"),
            ("network.protocol.version", "1.1"));

        new ActivityScrubber().OnEnd(activity);

        var tags = TagsOf(activity);
        tags.Should().ContainKey("server.address").WhoseValue.Should().Be("vssps.dev.azure.com");
        tags.Should().ContainKey(ActivityScrubber.ApiAreaTag).WhoseValue.Should().Be(area);
        tags.Should().NotContainKey("url.full");
        tags.Values.Select(value => value?.ToString()).Should().NotContain(value => value!.Contains("contoso") || value.Contains("SECRET"));
    }

    [Test]
    public void AClientSpanWithoutAnAzureDevOpsAddressGetsNoApiArea()
    {
        using var activity = Start(
            ActivityKind.Client,
            ("server.address", "example.communication.azure.com"),
            ("url.full", "https://example.communication.azure.com/emails:send?*"));

        new ActivityScrubber().OnEnd(activity);

        TagsOf(activity).Keys.Should().BeEquivalentTo("server.address");
    }

    [Test]
    public void AClientSpanWithoutAnAddressStaysWithoutAnApiArea()
    {
        using var activity = Start(ActivityKind.Client, ("http.request.method", "GET"));

        new ActivityScrubber().OnEnd(activity);

        TagsOf(activity).Keys.Should().BeEquivalentTo("http.request.method");
    }

    [Test]
    public void ATagThatIsNotOnTheListIsDroppedWhateverItIsCalled()
    {
        using var activity = Start(
            ActivityKind.Server,
            ("http.request.header.authorization", "Basic c2VjcmV0"),
            ("enduser.id", "alice"),
            ("something.new", "value"));

        new ActivityScrubber().OnEnd(activity);

        TagsOf(activity).Should().BeEmpty();
    }

    [Test]
    public void TheSpanOfAnAuditPassesUntouched()
    {
        var services = new ServiceCollection().AddMetrics().BuildServiceProvider();
        var telemetry = new AuditorTelemetry(services.GetRequiredService<System.Diagnostics.Metrics.IMeterFactory>());

        using var root = Source.StartActivity("root")!;
        var run = telemetry.StartAudit("contoso");
        run.Outcome = AuditOutcome.Succeeded;

        var audit = Activity.Current!;
        audit.Source.Name.Should().Be(AuditorTelemetry.Name);
        run.Dispose();

        new ActivityScrubber().OnEnd(audit);

        TagsOf(audit).Should()
            .ContainKey(AuditorTelemetry.OrganizationTag).WhoseValue.Should().Be("contoso");
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not a url")]
    [TestCase("https://vssps.dev.azure.com/contoso/graph/users")]
    [TestCase("https://vssps.dev.azure.com/_apis")]
    public void NoApiAreaCanBeNamedWithoutAnApisSegmentFollowedByOne(string? url)
    {
        ActivityScrubber.ApiAreaOf(url).Should().BeNull();
    }

    [Test]
    public void RefusesAMissingSpan()
    {
        var act = () => new ActivityScrubber().OnEnd(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}