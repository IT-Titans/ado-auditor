using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Rules.Pats;

public class PersonalAccessTokenValidForAllOrganizationsAuditRule : AuditRule, IPersonalAccessTokenAuditRule
{
    public PersonalAccessTokenValidForAllOrganizationsAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(AccessToken auditee)
    {
        Guard.IsNotNull(auditee);

        if (auditee.TargetAccountCount == 0)
        {
            return new RuleResult()
            {
                Reason = new PatIsValidForAllOrganizationsReason(auditee),
            };
        }

        if (auditee.TargetAccountCount > 1)
        {
            return new RuleResult()
            {
                Reason = new PatIsValidForMoreThanOneOrganizationReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new PatIsValidForOnlyOneOrganizationReason(auditee),
        };
    }
}