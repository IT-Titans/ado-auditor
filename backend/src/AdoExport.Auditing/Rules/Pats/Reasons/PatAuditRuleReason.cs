using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Pats.Reasons;

public abstract class PatAuditRuleReason : AuditRuleReason
{
    protected PatAuditRuleReason(AccessToken model)
        : base(Categories.Pats)
    {
        Metadata.Add(ModelMetadataKey, model);
    }
}