using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;

using AdoExport.Api.Telemetry;

using Microsoft.Extensions.DependencyInjection;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// The instruments and the span of an audit, with the one thing they may and may not say
/// about the audited organisation.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class AuditorTelemetryTests
{
    private const string TestSourceName = "AdoAuditor.Tests";

    private static readonly ActivitySource TestSource = new(TestSourceName);

    private readonly ServiceProvider _services;

    private readonly AuditorTelemetry _telemetry;

    private readonly MetricRecorder _metrics;

    private readonly ConcurrentQueue<Activity> _stopped = new();

    private readonly ActivityListener _listener;

    public AuditorTelemetryTests()
    {
        _services = new ServiceCollection().AddMetrics().BuildServiceProvider();

        var meters = _services.GetRequiredService<IMeterFactory>();
        _telemetry = new AuditorTelemetry(meters);
        _metrics = new MetricRecorder(meters);

        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is AuditorTelemetry.Name or TestSourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _stopped.Enqueue,
        };
        ActivitySource.AddActivityListener(_listener);
    }

    [TearDown]
    public void Dispose()
    {
        _listener.Dispose();
        _metrics.Dispose();
        _services.Dispose();
    }

    /// <summary>
    /// The spans of this test: the listener hears every test, so they are told apart by the
    /// trace of a root span that only this test starts.
    /// </summary>
    private IEnumerable<Activity> SpansOf(Activity root)
        => _stopped.Where(span => span.TraceId == root.TraceId && span.Source.Name == AuditorTelemetry.Name);

    [TestCase(AuditOutcome.Succeeded, "succeeded")]
    [TestCase(AuditOutcome.OrganizationNotFound, "organization_not_found")]
    [TestCase(AuditOutcome.TokenRejected, "token_rejected")]
    [TestCase(AuditOutcome.MissingPermissions, "missing_permissions")]
    [TestCase(AuditOutcome.Throttled, "throttled")]
    [TestCase(AuditOutcome.TimedOut, "timed_out")]
    [TestCase(AuditOutcome.IncompleteAnswer, "incomplete_answer")]
    [TestCase(AuditOutcome.Cancelled, "cancelled")]
    [TestCase(AuditOutcome.Failed, "failed")]
    public void CountsTheAuditAndMeasuresItsDurationUnderItsOutcome(AuditOutcome outcome, string tag)
    {
        using (var run = _telemetry.StartAudit(organizationName: null))
        {
            run.Outcome = outcome;
        }

        _metrics.Of("ado_auditor.audits")
            .Should()
            .ContainSingle()
            .Which.Should().Match<MetricRecorder.RecordedMeasurement>(m =>
                m.Value == 1 && m.Tags.Count == 1 && m.Tags["outcome"] == tag);
        _metrics.Of("ado_auditor.audit.duration")
            .Should()
            .ContainSingle()
            .Which.Should().Match<MetricRecorder.RecordedMeasurement>(m =>
                m.Value >= 0 && m.Tags.Count == 1 && m.Tags["outcome"] == tag);
    }

    [Test]
    public void AnAuditThatEndsWithoutAnOutcomeCountsAsFailed()
    {
        // This is what an exception leaves behind.
        _telemetry.StartAudit(organizationName: null).Dispose();

        _metrics.Of("ado_auditor.audits").Should().ContainSingle().Which.Tags["outcome"].Should().Be("failed");
    }

    [Test]
    public void DisposingAnAuditTwiceRecordsItOnce()
    {
        var run = _telemetry.StartAudit(organizationName: null);

        run.Dispose();
        run.Dispose();

        _metrics.Of("ado_auditor.audits").Should().ContainSingle();
        _metrics.Of("ado_auditor.audit.duration").Should().ContainSingle();
    }

    [Test]
    public void TheOrganizationNameIsNeverADimension()
    {
        using (var run = _telemetry.StartAudit("contoso-secret-org"))
        {
            run.Outcome = AuditOutcome.Succeeded;
        }

        _metrics.Of("ado_auditor.audits").Concat(_metrics.Of("ado_auditor.audit.duration"))
            .SelectMany(m => m.Tags.Values.Concat(m.Tags.Keys))
            .Should()
            .NotContain(value => value != null && value.Contains("contoso", StringComparison.Ordinal));
    }

    [Test]
    public void TheSpanOfAnAuditCarriesItsOutcomeAndNoOrganizationWithoutConsent()
    {
        using var root = TestSource.StartActivity("root")!;

        using (var run = _telemetry.StartAudit(organizationName: null))
        {
            run.Outcome = AuditOutcome.TokenRejected;
        }

        var span = SpansOf(root).Should().ContainSingle().Subject;
        span.OperationName.Should().Be(AuditorTelemetry.AuditSpanName);
        span.ParentSpanId.Should().Be(root.SpanId);
        span.GetTagItem("outcome").Should().Be("token_rejected");
        span.GetTagItem(AuditorTelemetry.OrganizationTag).Should().BeNull();
        span.Status.Should().Be(ActivityStatusCode.Unset, "a wrong token is the input of the user, not a failure of the service");
    }

    [Test]
    public void TheSpanOfAnAuditCarriesTheOrganizationNameWhenItIsGiven()
    {
        using var root = TestSource.StartActivity("root")!;

        using (var run = _telemetry.StartAudit("contoso"))
        {
            run.Outcome = AuditOutcome.Succeeded;
        }

        var span = SpansOf(root).Should().ContainSingle().Subject;
        span.GetTagItem(AuditorTelemetry.OrganizationTag).Should().Be("contoso");
        span.Status.Should().Be(ActivityStatusCode.Unset);
    }

    [TestCase(AuditOutcome.Failed, ActivityStatusCode.Error)]
    [TestCase(AuditOutcome.TimedOut, ActivityStatusCode.Error)]
    [TestCase(AuditOutcome.IncompleteAnswer, ActivityStatusCode.Error)]
    [TestCase(AuditOutcome.Throttled, ActivityStatusCode.Error)]
    [TestCase(AuditOutcome.Succeeded, ActivityStatusCode.Unset)]
    [TestCase(AuditOutcome.OrganizationNotFound, ActivityStatusCode.Unset)]
    [TestCase(AuditOutcome.MissingPermissions, ActivityStatusCode.Unset)]
    [TestCase(AuditOutcome.Cancelled, ActivityStatusCode.Unset)]
    public void OnlyTheFailuresOfTheServiceMarkTheSpanAsFailed(AuditOutcome outcome, ActivityStatusCode status)
    {
        using var root = TestSource.StartActivity("root")!;

        using (var run = _telemetry.StartAudit(organizationName: null))
        {
            run.Outcome = outcome;
        }

        SpansOf(root).Should().ContainSingle().Which.Status.Should().Be(status);
    }

    [Test]
    public void AnUnhandledExceptionIsCountedByTypeAndMarksTheCurrentSpanWithoutItsMessage()
    {
        using var root = TestSource.StartActivity("root")!;

        _telemetry.RecordUnhandledException(new InvalidOperationException("the user aad.SECRET could not be read"));

        _metrics.Of("ado_auditor.unhandled_exceptions")
            .Should()
            .ContainSingle()
            .Which.Should().Match<MetricRecorder.RecordedMeasurement>(m =>
                m.Value == 1 && m.Tags.Count == 1 && m.Tags["exception.type"] == "System.InvalidOperationException");

        root.Status.Should().Be(ActivityStatusCode.Error);
        var recorded = root.Events.Should().ContainSingle().Subject;
        recorded.Name.Should().Be("exception");
        recorded.Tags.Should().ContainSingle().Which.Should().Be(new KeyValuePair<string, object?>("exception.type", "System.InvalidOperationException"));
    }

    [Test]
    public void AnUnhandledExceptionOutsideOfASpanIsStillCounted()
    {
        Activity.Current = null;

        _telemetry.RecordUnhandledException(new TimeoutException());

        _metrics.Of("ado_auditor.unhandled_exceptions").Should().ContainSingle();
    }

    [Test]
    public void RefusesAMissingException()
    {
        var act = () => _telemetry.RecordUnhandledException(null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void RefusesAMissingMeterFactory()
    {
        var act = () => new AuditorTelemetry(null!);

        act.Should().Throw<ArgumentNullException>();
    }
}