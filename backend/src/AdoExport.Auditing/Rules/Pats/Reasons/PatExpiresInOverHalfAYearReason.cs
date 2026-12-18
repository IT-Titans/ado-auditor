using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Pats.Reasons;

public class PatExpiresInOverHalfAYearReason : PatAuditRuleReason
{
    public PatExpiresInOverHalfAYearReason(AccessToken model)
        : base(model)
    {
        Severity = Severities.Critical;
    }

    public override Guid Id { get; } = Guid.Parse("05f06a6b-5f3d-4f16-bb63-7e035c962f48");
}