using System.Diagnostics;
using System.Diagnostics.Metrics;

using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Versioning;

namespace AdoExport.Api.Telemetry;

/// <summary>
/// The instruments and the span source of the backend.
/// </summary>
/// <remarks>
/// The instruments exist whether or not an exporter is configured. Without a listener,
/// recording on them does nothing and costs next to nothing, which is what lets the code
/// that records stay free of a check for "is telemetry on".
/// <para>
/// Nothing recorded here may identify an audit or say anything about the audited
/// organisation. Dimensions are fixed sets or type names, never values from a request. The
/// one exception is the organisation name on the audit span, which the caller passes only
/// when the user accepted anonymous logging.
/// </para>
/// </remarks>
public sealed class AuditorTelemetry
{
    /// <summary>
    /// The name of the meter and of the activity source.
    /// </summary>
    public const string Name = "AdoAuditor";

    /// <summary>
    /// The name of the span around one audit.
    /// </summary>
    public const string AuditSpanName = "ado_auditor.audit";

    /// <summary>
    /// The attribute of the audit span that holds the organisation name, set only with the
    /// consent of the user.
    /// </summary>
    public const string OrganizationTag = "ado_auditor.organization";

    public const string OutcomeTag = "outcome";

    private static readonly ActivitySource Source = new(Name, BuildInfo.CurrentVersion);

    /// <summary>
    /// The upper bounds, in seconds, of the buckets of the audit duration.
    /// </summary>
    internal static readonly double[] AuditDurationBuckets = [0.5, 1, 2, 5, 10, 20, 30, 60, 120, 300];

    private readonly Counter<long> _audits;

    private readonly Histogram<double> _auditDuration;

    private readonly Counter<long> _unhandledExceptions;

    private readonly Counter<long> _mailsDropped;

    private readonly Counter<long> _mailSends;

    public AuditorTelemetry(IMeterFactory meterFactory)
    {
        Guard.IsNotNull(meterFactory);

        var meter = meterFactory.Create(Name, BuildInfo.CurrentVersion);

        _audits = meter.CreateCounter<long>(
            "ado_auditor.audits",
            unit: "{audit}",
            description: "Audits that ended, by outcome.");

        // The default boundaries of the SDK suit milliseconds. An audit takes seconds to minutes.
        _auditDuration = meter.CreateHistogram<double>(
            "ado_auditor.audit.duration",
            unit: "s",
            description: "How long an audit took from the start of the request until its outcome was known, by outcome.",
            tags: null,
            advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = AuditDurationBuckets });

        _unhandledExceptions = meter.CreateCounter<long>(
            "ado_auditor.unhandled_exceptions",
            unit: "{exception}",
            description: "Exceptions that reached the exception middleware, by exception type.");

        _mailsDropped = meter.CreateCounter<long>(
            "ado_auditor.mails_dropped",
            unit: "{mail}",
            description: "Mails that were not queued because the queue was full or the service was stopping.");

        _mailSends = meter.CreateCounter<long>(
            "ado_auditor.mail_sends",
            unit: "{mail}",
            description: "Queued mails that were handed to the mail service, by result.");
    }

    /// <summary>
    /// Starts measuring one audit and opens its span.
    /// </summary>
    /// <param name="organizationName">The organisation name for the span, or <c>null</c>.
    /// Pass it only when the user accepted anonymous logging.</param>
    public AuditRun StartAudit(string? organizationName)
    {
        var activity = Source.StartActivity(AuditSpanName);

        if (organizationName is not null)
        {
            activity?.SetTag(OrganizationTag, organizationName);
        }

        return new AuditRun(this, activity);
    }

    /// <summary>
    /// Counts an exception that reached the exception middleware and marks the current span
    /// as failed.
    /// </summary>
    /// <remarks>
    /// Only the type of the exception is recorded. Its message can carry values from the
    /// audited organisation, such as the id in a failed lookup. The message and the stack
    /// trace stay in the log and in the error report mail.
    /// </remarks>
    public void RecordUnhandledException(Exception exception)
    {
        Guard.IsNotNull(exception);

        var type = exception.GetType().FullName ?? exception.GetType().Name;

        _unhandledExceptions.Add(1, new KeyValuePair<string, object?>("exception.type", type));

        var activity = Activity.Current;
        if (activity is null)
        {
            return;
        }

        activity.AddEvent(new ActivityEvent(
            "exception",
            tags: new ActivityTagsCollection { ["exception.type"] = type }));
        activity.SetStatus(ActivityStatusCode.Error);
    }

    internal void RecordMailDropped(MailKind kind, string reason)
        => _mailsDropped.Add(
            1,
            new KeyValuePair<string, object?>("mail", kind.ToTagValue()),
            new KeyValuePair<string, object?>("reason", reason));

    internal void RecordMailSend(MailKind kind, bool sent)
        => _mailSends.Add(
            1,
            new KeyValuePair<string, object?>("mail", kind.ToTagValue()),
            new KeyValuePair<string, object?>("result", sent ? "sent" : "failed"));

    internal void RecordAudit(AuditOutcome outcome, double seconds)
    {
        var tag = new KeyValuePair<string, object?>(OutcomeTag, outcome.ToTagValue());

        _audits.Add(1, tag);
        _auditDuration.Record(seconds, tag);
    }

    /// <summary>
    /// One audit being measured. Disposing it records the outcome and closes the span.
    /// </summary>
    public sealed class AuditRun : IDisposable
    {
        private readonly AuditorTelemetry _telemetry;

        private readonly Activity? _activity;

        private readonly long _started = Stopwatch.GetTimestamp();

        private bool _disposed;

        internal AuditRun(AuditorTelemetry telemetry, Activity? activity)
        {
            _telemetry = telemetry;
            _activity = activity;
        }

        /// <summary>
        /// Gets or sets how the audit ended. An audit that ends without anyone setting it,
        /// by an exception, counts as failed.
        /// </summary>
        public AuditOutcome Outcome { get; set; } = AuditOutcome.Failed;

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _telemetry.RecordAudit(Outcome, Stopwatch.GetElapsedTime(_started).TotalSeconds);

            if (_activity is null)
            {
                return;
            }

            _activity.SetTag(OutcomeTag, Outcome.ToTagValue());

            // Only what is the service's own failure marks the span. A wrong token or an
            // unknown organisation is the user's input, and a cancel is the user's decision.
            if (Outcome is AuditOutcome.Failed or AuditOutcome.TimedOut or AuditOutcome.Throttled or AuditOutcome.IncompleteAnswer)
            {
                _activity.SetStatus(ActivityStatusCode.Error);
            }

            _activity.Dispose();
        }
    }
}