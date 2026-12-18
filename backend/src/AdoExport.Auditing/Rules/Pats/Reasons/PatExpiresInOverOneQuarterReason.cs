using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Pats.Reasons;

public class PatExpiresInOverOneQuarterReason : PatAuditRuleReason
{
    public PatExpiresInOverOneQuarterReason(AccessToken model)
        : base(model)
    {
        Severity = Severities.Warning;
    }

    public override Guid Id { get; } = Guid.Parse("27bd636c-6a92-4c77-9023-d91d3a0dc129");
}