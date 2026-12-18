namespace AdoExport.Api.Telemetry;

/// <summary>
/// How an audit ended, as far as the operator needs to tell the cases apart. The cases are
/// the ones <c>AuditController.StartAudit</c> distinguishes in its answer.
/// </summary>
public enum AuditOutcome
{
    /// <summary>
    /// Any failure that is none of the cases below, including an exception.
    /// </summary>
    Failed = 0,

    Succeeded,

    OrganizationNotFound,

    TokenRejected,

    MissingPermissions,

    Throttled,

    TimedOut,

    IncompleteAnswer,

    Cancelled,
}

public static class AuditOutcomeExtensions
{
    /// <summary>
    /// The value of the <c>outcome</c> dimension. A fixed set, so that it stays safe as a
    /// metric dimension.
    /// </summary>
    public static string ToTagValue(this AuditOutcome outcome) => outcome switch
    {
        AuditOutcome.Succeeded => "succeeded",
        AuditOutcome.OrganizationNotFound => "organization_not_found",
        AuditOutcome.TokenRejected => "token_rejected",
        AuditOutcome.MissingPermissions => "missing_permissions",
        AuditOutcome.Throttled => "throttled",
        AuditOutcome.TimedOut => "timed_out",
        AuditOutcome.IncompleteAnswer => "incomplete_answer",
        AuditOutcome.Cancelled => "cancelled",
        _ => "failed",
    };
}