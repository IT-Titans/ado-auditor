using AdoExport.Auditing.Model;
using AdoExport.Auditing.Rules;
using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.Pats.Reasons;
using AdoExport.Auditing.Rules.SshKeys;
using AdoExport.Auditing.Rules.SshKeys.Reasons;
using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Tests.Rules;

/// <summary>
/// Verifies which rules make up each rule set and in which order. A rule that is dropped from a set
/// silently stops being reported.
/// </summary>
[TestFixture]
public class AuditRuleSetTests
{
    private sealed class TestRules : AuditRules<string>
    {
        public TestRules(params IAuditRule<string>[] rules)
        {
            Rules = rules;
        }
    }

    private sealed class FixedRule(AuditRuleReason reason) : IAuditRule<string>
    {
        public RuleResult Audit(string auditee) => new() { Reason = reason };
    }

    [Test]
    public void Audit_WithoutRules_ReturnsEmptyResultForTheAuditee()
    {
        var result = new TestRules().Audit("auditee");

        result.Auditee.Should().Be("auditee");
        result.RuleResults.Should().BeEmpty();
    }

    [Test]
    public void Audit_WithSeveralRules_ReturnsOneResultPerRuleInOrder()
    {
        var first = new PatHasAppScopeReason(TestData.Token());
        var second = new PatHasLimitedScopeReason(TestData.Token());

        var result = new TestRules(new FixedRule(first), new FixedRule(second)).Audit("auditee");

        result.RuleResults.Select(r => r.Reason).Should().Equal(first, second);
    }

    [Test]
    public void PersonalAccessTokenAuditRules_ApplyExpiryScopeAndOrganizationRulesInOrder()
    {
        var token = TestData.Token(
            validFrom: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            lifetime: TimeSpan.FromDays(364),
            scope: "app_token",
            targetAccounts: 0);

        var result = new PersonalAccessTokenAuditRules(TestData.Snapshot()).Audit(token);

        result.Auditee.Should().BeSameAs(token);
        result.RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(PatExpiresInOverHalfAYearReason),
            typeof(PatHasAppScopeReason),
            typeof(PatIsValidForAllOrganizationsReason));
    }

    [Test]
    public void SshKeysAuditRules_ApplyExpiryAndOrganizationRulesInOrder()
    {
        var key = TestData.Token(
            AccessTokenKind.SshKey,
            validFrom: new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
            lifetime: TimeSpan.FromDays(365),
            targetAccounts: 2);

        var result = new SshKeysAuditRules(TestData.Snapshot()).Audit(key);

        result.RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(SshKeyExpiresInOverAYearReason),
            typeof(SshKeyIsValidForMoreThanOneOrganizationReason));
    }

    [Test]
    public void UserAuditRules_ApplyTypePatLimitAndAdminRulesInOrder()
    {
        var user = TestData.User("u1", metaType: "guest");

        var result = new UserAuditRules(TestData.Snapshot()).Audit(user);

        result.RuleResults.Select(r => r.Reason.GetType()).Should().Equal(
            typeof(UserIsOfTypeGuestReason),
            typeof(UserIsWithinOverallPatLimitReason),
            typeof(UserIsNotOrganizationAdminReason));
    }

    [Test]
    public void Rules_RejectMissingAuditData()
    {
        Assert.Throws<ArgumentNullException>(() => _ = new UserTypeAuditRule(null!));
    }

}