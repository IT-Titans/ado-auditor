using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules.SshKeys;
using AdoExport.Auditing.Rules.SshKeys.Reasons;

namespace AdoExport.Auditing.Tests.Rules.SshKeys;

[TestFixture]
public class SshKeyValidForAllOrganizationsAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => CreateSut().Audit(null!));
    }

    [Test]
    public void Audit_WhenNoTargetAccountIsNamed_FlagsKeyAsValidForAllOrganizationsAsCritical()
    {
        var ruleResult = CreateSut().Audit(CreateKey(targetAccounts: 0));

        ruleResult.AssertRuleResult<SshKeyIsValidForAllOrganizationsReason>(Categories.Pats, Severities.Critical);
    }

    [Test]
    public void Audit_WhenKeyIsBoundToExactlyOneOrganization_IsOk()
    {
        var ruleResult = CreateSut().Audit(CreateKey(targetAccounts: 1));

        ruleResult.AssertRuleResult<SshKeyIsValidForOnlyOneOrganizationReason>(Categories.Pats, Severities.Ok);
    }

    [TestCase(2)]
    [TestCase(3)]
    [TestCase(50)]
    public void Audit_WhenKeyIsBoundToMoreThanOneOrganization_WarnsAboutIt(int organizations)
    {
        var ruleResult = CreateSut().Audit(CreateKey(organizations));

        ruleResult.AssertRuleResult<SshKeyIsValidForMoreThanOneOrganizationReason>(Categories.Pats, Severities.Warning);
    }

    private static SshKeyValidForAllOrganizationsAuditRule CreateSut()
    {
        return new SshKeyValidForAllOrganizationsAuditRule(TestData.Snapshot());
    }

    private static AccessToken CreateKey(int targetAccounts)
    {
        return TestData.Token(AccessTokenKind.SshKey, targetAccounts: targetAccounts);
    }
}