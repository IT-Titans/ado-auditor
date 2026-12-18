using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Pats;

public class PersonalAccessTokenAuditRules : AuditRules<AccessToken>
{
    public PersonalAccessTokenAuditRules(OrganizationSnapshot snapshot)
    {
        Rules =
        [
            new PersonalAccessTokenExpiryAuditRule(snapshot),
            new PersonalAccessTokenScopesAuditRule(snapshot),
            new PersonalAccessTokenValidForAllOrganizationsAuditRule(snapshot),
        ];
    }

}