using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Rules.Pats;

public class PersonalAccessTokenScopesAuditRule : AuditRule, IPersonalAccessTokenAuditRule
{
    public PersonalAccessTokenScopesAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(AccessToken auditee)
    {
        Guard.IsNotNull(auditee);

        if (auditee.Scope == "app_token")
        {
            return new RuleResult()
            {
                Reason = new PatHasAppScopeReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new PatHasLimitedScopeReason(auditee),
        };
    }
}