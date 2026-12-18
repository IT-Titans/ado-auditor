using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Users;

public class UserAuditRules : AuditRules<OrganizationUser>
{
    public UserAuditRules(OrganizationSnapshot snapshot)
    {
        Rules =
        [
            new UserTypeAuditRule(snapshot),
            new UserPatsAuditRule(snapshot),
            new UserOrganizationAdminAuditRule(snapshot),
        ];
    }
}