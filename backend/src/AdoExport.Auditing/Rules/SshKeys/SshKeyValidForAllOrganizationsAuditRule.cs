using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.SshKeys.Reasons;

namespace AdoExport.Auditing.Rules.SshKeys;

public class SshKeyValidForAllOrganizationsAuditRule : AuditRule, ISshKeyAuditRule
{
    public SshKeyValidForAllOrganizationsAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    public RuleResult Audit(AccessToken auditee)
    {
        Guard.IsNotNull(auditee);

        if (auditee.TargetAccountCount == 0)
        {
            return new RuleResult()
            {
                Reason = new SshKeyIsValidForAllOrganizationsReason(auditee),
            };
        }

        if (auditee.TargetAccountCount > 1)
        {
            return new RuleResult()
            {
                Reason = new SshKeyIsValidForMoreThanOneOrganizationReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new SshKeyIsValidForOnlyOneOrganizationReason(auditee),
        };
    }
}