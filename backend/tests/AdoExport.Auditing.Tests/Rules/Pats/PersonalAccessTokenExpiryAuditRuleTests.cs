using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Pats;

[TestFixture]
public class PersonalAccessTokenExpiryAuditRuleTests
{
    [Test]
    public void Audit_WhenAuditeeIsNull_Throws()
    {
        var sut = new PersonalAccessTokenExpiryAuditRule(TestData.Snapshot());

        Assert.Throws<ArgumentNullException>(() => sut.Audit(null!));
    }

    private static IEnumerable<TestCaseData> ExpiryTestCaseSource()
    {
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 0, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 1, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 29, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 30, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 31, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 59, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 60, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 61, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 89, Severities.Ok);
        yield return new TestCaseData(typeof(PatExpiresWithinShortTimeRangeReason), 90, Severities.Ok);

        yield return new TestCaseData(typeof(PatExpiresInOverOneQuarterReason), 91, Severities.Warning);
        yield return new TestCaseData(typeof(PatExpiresInOverOneQuarterReason), 179, Severities.Warning);
        yield return new TestCaseData(typeof(PatExpiresInOverOneQuarterReason), 180, Severities.Warning);

        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 181, Severities.Critical);
        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 182, Severities.Critical);
        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 354, Severities.Critical);
        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 355, Severities.Critical);
        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 356, Severities.Critical);
        yield return new TestCaseData(typeof(PatExpiresInOverHalfAYearReason), 357, Severities.Critical);
    }

    [TestCaseSource(nameof(ExpiryTestCaseSource))]
    public void Audit_ReturnsExpectedReasonForGivenExpiry(Type expectedType, int daysValid, Severities expectedSeverity)
    {
        var auditee = TestData.Token(daysValid);

        var ruleResult = new PersonalAccessTokenExpiryAuditRule(TestData.Snapshot()).Audit(auditee);

        ruleResult.AssertRuleResult(expectedType, Categories.Pats, expectedSeverity);
    }
}