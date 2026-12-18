namespace AdoExport.Api.Services.Notifications;

/// <summary>
/// The mails that nobody waits for and that therefore go through the <see cref="IMailQueue" />.
/// </summary>
public enum MailKind
{
    AuditMetrics,

    ErrorReport,
}

public static class MailKindExtensions
{
    /// <summary>
    /// Names the mail in the log, for example "audit metrics".
    /// </summary>
    public static string Describe(this MailKind kind) => kind switch
    {
        MailKind.AuditMetrics => "audit metrics",
        MailKind.ErrorReport => "error report",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of mail."),
    };

    /// <summary>
    /// The value of the <c>mail</c> dimension of the mail instruments.
    /// </summary>
    public static string ToTagValue(this MailKind kind) => kind switch
    {
        MailKind.AuditMetrics => "audit_metrics",
        MailKind.ErrorReport => "error_report",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown kind of mail."),
    };
}