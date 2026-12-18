using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Rules.Pats;

public class PersonalAccessTokenExpiryAuditRule : AuditRule, IPersonalAccessTokenAuditRule
{
    public PersonalAccessTokenExpiryAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(AccessToken auditee)
    {
        Guard.IsNotNull(auditee);

        var lifetime = auditee.ValidTo - auditee.ValidFrom;

        if (lifetime > TimeSpan.FromDays(GetDaysPerHalfYear()))
        {
            return new RuleResult()
            {
                Reason = new PatExpiresInOverHalfAYearReason(auditee),
            };
        }

        if (lifetime > TimeSpan.FromDays(GetDaysPerQuarter()))
        {
            return new RuleResult()
            {
                Reason = new PatExpiresInOverOneQuarterReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new PatExpiresWithinShortTimeRangeReason(auditee),
        };
    }

    private static int GetDaysPerQuarter()
    {
        return 90;
    }

    private static int GetDaysPerHalfYear()
    {
        return 180;
    }
}