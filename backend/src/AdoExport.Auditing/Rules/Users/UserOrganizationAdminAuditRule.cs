using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Rules.Users;

public class UserOrganizationAdminAuditRule : AuditRule, IUserAuditRule
{
    public UserOrganizationAdminAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(OrganizationUser auditee)
    {
        Guard.IsNotNull(auditee);

        // The set covers nested groups and users without an entitlement; the direct check keeps the result
        // right for data that was gathered without it.
        var isOrganizationAdmin = Snapshot.OrganizationAdministratorDescriptors.Contains(auditee.Descriptor)
            || (Snapshot.GroupMemberships.TryGetValue(auditee.Descriptor, out var groups)
                && groups.Any(group => group.IsOrganizationAdministratorsGroup));

        if (isOrganizationAdmin)
        {
            return new RuleResult()
            {
                Reason = new UserIsOrganizationAdminReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new UserIsNotOrganizationAdminReason(auditee),
        };
    }
}