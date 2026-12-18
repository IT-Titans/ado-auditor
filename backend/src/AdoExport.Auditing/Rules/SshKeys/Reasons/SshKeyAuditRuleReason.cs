using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.SshKeys.Reasons;

public abstract class SshKeyAuditRuleReason : AuditRuleReason
{
    protected SshKeyAuditRuleReason(AccessToken model)
        : base(Categories.Pats)
    {
        Metadata.Add(ModelMetadataKey, model);
    }
}