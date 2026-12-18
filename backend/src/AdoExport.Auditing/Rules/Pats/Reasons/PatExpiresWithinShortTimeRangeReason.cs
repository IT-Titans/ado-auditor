using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Pats.Reasons;

public class PatExpiresWithinShortTimeRangeReason : PatAuditRuleReason
{
    public PatExpiresWithinShortTimeRangeReason(AccessToken model)
        : base(model)
    {
        Severity = Severities.Ok;
    }

    public override Guid Id { get; } = Guid.Parse("1529f5ce-6264-4296-8d54-605e68836317");
}