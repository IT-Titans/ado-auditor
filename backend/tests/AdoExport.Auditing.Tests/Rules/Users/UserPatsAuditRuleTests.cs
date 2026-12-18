using AdoExport.Auditing.Rules.Users;
using AdoExport.Auditing.Rules.Users.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Users;

[TestFixture]
public class UserPatsAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = new UserPatsAuditRule(TestData.Snapshot());

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    // ReSharper disable once InconsistentNaming
    private static IEnumerable<TestCaseData> NumberOfPATsTestCases()
    {
        yield return new TestCaseData(typeof(UserIsWithinOverallPatLimitReason), 0, Severities.Ok);
        yield return new TestCaseData(typeof(UserIsWithinOverallPatLimitReason), 1, Severities.Ok);
        yield return new TestCaseData(typeof(UserIsWithinOverallPatLimitReason), 2, Severities.Ok);
        yield return new TestCaseData(typeof(UserIsWithinOverallPatLimitReason), 3, Severities.Ok);

        yield return new TestCaseData(typeof(UserExceedsOverallPatLimitReason), 4, Severities.Warning);
        yield return new TestCaseData(typeof(UserExceedsOverallPatLimitReason), 5, Severities.Warning);
    }

    [TestCaseSource(nameof(NumberOfPATsTestCases))]
    public void Audit_ReturnsExpectedReasonForGivenNumberOfPATs(Type expectedReasonType, int numberOfPats, Severities expectedSeverity)
    {
        var auditee = TestData.User("auditee");
        var stranger = TestData.User("stranger");

        // generate required amount of PATs for the auditee
        var auditeePats = Enumerable
            .Range(0, numberOfPats)
            .Select(_ => TestData.Token(owner: auditee))
            .ToArray();

        var snapshot = TestData.Snapshot(tokens:
        [
            TestData.Token(owner: stranger), // add PAT not related to our auditee
            .. auditeePats,
            TestData.Token(owner: stranger), // add PAT not related to our auditee
        ]);

        var ruleResult = new UserPatsAuditRule(snapshot).Audit(auditee);

        ruleResult.AssertRuleResult(expectedReasonType, Categories.Users, expectedSeverity);
    }

}