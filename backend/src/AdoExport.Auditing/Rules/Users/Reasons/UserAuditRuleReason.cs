using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Users.Reasons;

public abstract class UserAuditRuleReason : AuditRuleReason
{
    protected UserAuditRuleReason(OrganizationUser model)
        : base(Categories.Users)
    {
        Metadata.Add(ModelMetadataKey, model);
    }
}