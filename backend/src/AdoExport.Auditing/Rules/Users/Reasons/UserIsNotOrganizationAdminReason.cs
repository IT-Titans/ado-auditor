using AdoExport.Auditing.Model;

namespace AdoExport.Auditing.Rules.Users.Reasons;

public class UserIsNotOrganizationAdminReason : UserAuditRuleReason
{
    public UserIsNotOrganizationAdminReason(OrganizationUser model)
        : base(model)
    {
        Severity = Severities.Ok;
    }

    public override Guid Id { get; } = Guid.Parse("14cf0a21-aa67-4a11-8cea-abf0bfaec4b1");
}