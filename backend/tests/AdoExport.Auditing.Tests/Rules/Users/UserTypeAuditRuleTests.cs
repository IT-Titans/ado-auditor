using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Users;

[TestFixture]
public class UserTypeAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = CreateSut();

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    [Test]
    public void Audit_WhenAuditeeIsMember_ReturnsUserIsOfTypeMemberReason()
    {
        var ruleResult = CreateSut().Audit(TestData.User(metaType: "member"));

        ruleResult.AssertRuleResult<UserIsOfTypeMemberReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenAuditeeIsGuest_ReturnsUserIsOfTypeGuestReason()
    {
        var ruleResult = CreateSut().Audit(TestData.User(metaType: "guest"));

        ruleResult.AssertRuleResult<UserIsOfTypeGuestReason>(Categories.Users, Severities.Warning);
    }

    [Test]
    public void Audit_WhenAuditeeIsBuildAgent_ReturnsUserIsOfTypeBuildAgentReason()
    {
        var ruleResult = CreateSut().Audit(TestData.User(metaType: null, domain: "build"));

        ruleResult.AssertRuleResult<UserIsOfTypeBuildAgentReason>(Categories.Users, Severities.Ok);
    }

    [Test]
    public void Audit_WhenAuditeeIsAgentPool_ReturnsUserIsOfTypeAgentPoolReason()
    {
        var ruleResult = CreateSut().Audit(TestData.User(metaType: null, domain: "agentpool"));

        ruleResult.AssertRuleResult<UserIsOfTypeAgentPoolReason>(Categories.Users, Severities.Ok);
    }

    private static UserTypeAuditRule CreateSut()
    {
        return new UserTypeAuditRule(TestData.Snapshot());
    }
}