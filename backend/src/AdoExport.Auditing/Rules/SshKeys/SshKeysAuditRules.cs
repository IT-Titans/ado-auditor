using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.SshKeys;

public class SshKeysAuditRules : AuditRules<AccessToken>
{
    public SshKeysAuditRules(OrganizationSnapshot snapshot)
    {
        Rules =
        [
            new SshKeyExpiryAuditRule(snapshot),
            new SshKeyValidForAllOrganizationsAuditRule(snapshot),
        ];
    }
}