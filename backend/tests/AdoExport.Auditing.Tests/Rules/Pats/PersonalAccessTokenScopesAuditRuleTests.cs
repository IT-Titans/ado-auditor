using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Pats;

[TestFixture]
public class PersonalAccessTokenScopesAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = CreateSut();

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    private static IEnumerable<TestCaseData> ScopesWithoutAppTokenScope()
    {
        yield return new TestCaseData("not_app_token");
        yield return new TestCaseData("vso.tokenmanagement");
        yield return new TestCaseData("vso.tokenmanagement vso.memberships");
    }

    [TestCaseSource(nameof(ScopesWithoutAppTokenScope))]
    public void Audit_WhenScopesHasNotAppTokenScope_ReturnsPatHasLimitedScopeReason(string scopes)
    {
        var ruleResult = CreateSut().Audit(TestData.Token(scope: scopes));

        ruleResult.AssertRuleResult<PatHasLimitedScopeReason>(Categories.Pats, Severities.Ok);
    }

    [Test]
    public void Audit_WhenScopesHasAppTokenScope_ReturnsPatHasAppScopeReason()
    {
        var ruleResult = CreateSut().Audit(TestData.Token(scope: "app_token"));

        ruleResult.AssertRuleResult<PatHasAppScopeReason>(Categories.Pats, Severities.Critical);
    }

    private static PersonalAccessTokenScopesAuditRule CreateSut()
    {
        return new PersonalAccessTokenScopesAuditRule(TestData.Snapshot());
    }
}