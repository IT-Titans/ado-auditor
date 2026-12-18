using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Rules.Users;

public class UserPatsAuditRule : AuditRule, IUserAuditRule
{
    /// <summary>
    /// Todo: This needs to be moved into a configuration that is used in the auditor as well (<see cref="NotesOnRulesService" />).
    /// </summary>
    private const int NumberOfAllowedPats = 3;

    public UserPatsAuditRule(OrganizationSnapshot snapshot)
        : base(snapshot)
    {
    }

    /// <inheritdoc />
    public RuleResult Audit(OrganizationUser auditee)
    {
        Guard.IsNotNull(auditee);

        var totalUserPats = Snapshot
            .Tokens
            .Count(token => token.Kind == AccessTokenKind.PersonalAccessToken
                && string.Equals(token.Owner.Descriptor, auditee.Descriptor, StringComparison.OrdinalIgnoreCase));

        if (totalUserPats > NumberOfAllowedPats)
        {
            return new RuleResult()
            {
                Reason = new UserExceedsOverallPatLimitReason(auditee),
            };
        }

        return new RuleResult()
        {
            Reason = new UserIsWithinOverallPatLimitReason(auditee),
        };
    }
}