using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.SshKeys.Reasons;

namespace AdoExport.Auditing.Rules.SshKeys;

public class SshKeyExpiryAuditRule : AuditRule, ISshKeyAuditRule
{
    private const int DaysPerYear = 365;

    public SshKeyExpiryAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    public RuleResult Audit(AccessToken auditee)
    {
        Guard.IsNotNull(auditee);

        var lifetime = auditee.ValidTo - auditee.ValidFrom;

        if (lifetime >= TimeSpan.FromDays(DaysPerYear))
        {
            return new RuleResult()
            {
                Reason = new SshKeyExpiresInOverAYearReason(auditee),
            };
        }

        if (lifetime >= TimeSpan.FromDays(DaysPerYear / 2))
        {
            return new RuleResult()
            {
                Reason = new SshKeyExpiresInOverHalfAYearReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new SshKeyExpiresWithinShortTimeRangeReason(auditee),
        };
    }
}