using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Rules.Users;

public class UserTypeAuditRule : AuditRule, IUserAuditRule
{
    public UserTypeAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(OrganizationUser auditee)
    {
        Guard.IsNotNull(auditee);

        AuditRuleReason reason = auditee.Kind switch
        {
            UserKind.Guest => new UserIsOfTypeGuestReason(auditee),
            UserKind.BuildIdentity => new UserIsOfTypeBuildAgentReason(auditee),
            UserKind.AgentPoolIdentity => new UserIsOfTypeAgentPoolReason(auditee),
            UserKind.Member => new UserIsOfTypeMemberReason(auditee),
            _ => new UserIsOfTypeUnknownReason(auditee),
        };

        return new RuleResult()
        {
            Reason = reason,
        };
    }
}