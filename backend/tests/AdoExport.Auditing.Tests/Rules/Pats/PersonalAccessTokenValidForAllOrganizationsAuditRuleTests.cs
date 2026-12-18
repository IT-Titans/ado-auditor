using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Pats;

[TestFixture]
public class PersonalAccessTokenValidForAllOrganizationsAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = CreateSut();

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    [Test]
    public void Audit_WhenTargetAccountsHasSingleEntry_ReturnsPatIsValidForOnlyOneOrganizationReason()
    {
        var ruleResult = CreateSut().Audit(TestData.Token(targetAccounts: 1));

        ruleResult.AssertRuleResult<PatIsValidForOnlyOneOrganizationReason>(Categories.Pats, Severities.Ok);
    }

    [Test]
    public void Audit_WhenTargetAccountsHasMultipleEntries_ReturnsPatIsValidForMoreThanOneOrganizationReason()
    {
        var ruleResult = CreateSut().Audit(TestData.Token(targetAccounts: 2));

        ruleResult.AssertRuleResult<PatIsValidForMoreThanOneOrganizationReason>(Categories.Pats, Severities.Warning);
    }

    [Test]
    public void Audit_WhenNoTargetAccountIsNamed_ReturnsPatIsValidForAllOrganizationsReason()
    {
        var ruleResult = CreateSut().Audit(TestData.Token(targetAccounts: 0));

        ruleResult.AssertRuleResult<PatIsValidForAllOrganizationsReason>(Categories.Pats, Severities.Critical);
    }

    private static PersonalAccessTokenValidForAllOrganizationsAuditRule CreateSut()
    {
        return new PersonalAccessTokenValidForAllOrganizationsAuditRule(TestData.Snapshot());
    }
}