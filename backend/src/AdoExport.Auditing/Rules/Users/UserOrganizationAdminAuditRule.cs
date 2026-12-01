using AdoExport.Auditing.Rules.Users.Reasons;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Models;

namespace AdoExport.Auditing.Rules.Users;

public class UserOrganizationAdminAuditRule : AuditRule, IUserAuditRule
{
    public UserOrganizationAdminAuditRule(RawAuditData rawAuditData)
        : base(rawAuditData)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(UserDto auditee)
    {
        Guard.IsNotNull(auditee);

        // The set covers nested groups and users without an entitlement; the direct check keeps the result
        // right for data that was gathered without it.
        var isOrganizationAdmin = RawAuditData.OrganizationAdministratorDescriptors.Contains(auditee.Descriptor)
            || (RawAuditData.UserGroupMemberships.TryGetValue(auditee.Descriptor, out var groups)
                && groups.Any(group => group.PrincipalName.EndsWith(AdoApiClient.OrganizationAdministratorsGroupSuffix)));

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