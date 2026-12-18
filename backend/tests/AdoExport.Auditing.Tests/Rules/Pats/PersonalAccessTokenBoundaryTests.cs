using AdoExport.Auditing.Rules.Pats;
using AdoExport.Auditing.Rules.Pats.Reasons;

namespace AdoExport.Auditing.Tests.Rules.Pats;

/// <summary>
/// Sub-day boundaries and unusual inputs for the PAT rules. The day-granular boundaries live in the
/// expiry rule tests next to this file.
/// </summary>
[TestFixture]
public class PersonalAccessTokenBoundaryTests
{
    private static readonly DateTimeOffset ValidFrom = TestData.ValidFrom;

    [Test]
    public void Expiry_OneHourOverTheQuarterBoundary_IsWarning()
    {
        var result = AuditExpiry(ValidFrom, ValidFrom.AddDays(90).AddHours(1));

        result.AssertRuleResult<PatExpiresInOverOneQuarterReason>(Categories.Pats, Severities.Warning);
    }

    [Test]
    public void Expiry_OneHourUnderTheQuarterBoundary_IsOk()
    {
        var result = AuditExpiry(ValidFrom, ValidFrom.AddDays(90).AddHours(-1));

        result.AssertRuleResult<PatExpiresWithinShortTimeRangeReason>(Categories.Pats, Severities.Ok);
    }

    [Test]
    public void Expiry_OneHourOverTheHalfYearBoundary_IsCritical()
    {
        var result = AuditExpiry(ValidFrom, ValidFrom.AddDays(180).AddHours(1));

        result.AssertRuleResult<PatExpiresInOverHalfAYearReason>(Categories.Pats, Severities.Critical);
    }

    [Test]
    public void Expiry_OneHourUnderTheHalfYearBoundary_IsWarning()
    {
        var result = AuditExpiry(ValidFrom, ValidFrom.AddDays(180).AddHours(-1));

        result.AssertRuleResult<PatExpiresInOverOneQuarterReason>(Categories.Pats, Severities.Warning);
    }

    [Test]
    public void Expiry_TimestampsWithDifferentOffsets_AreComparedAsInstants()
    {
        // 90 days and 1 hour apart in absolute time, written with different offsets.
        var result = AuditExpiry(
            DateTimeOffset.Parse("2025-01-01T00:00:00+00:00", System.Globalization.CultureInfo.InvariantCulture),
            DateTimeOffset.Parse("2025-04-01T03:00:00+02:00", System.Globalization.CultureInfo.InvariantCulture));

        result.AssertRuleResult<PatExpiresInOverOneQuarterReason>(Categories.Pats, Severities.Warning);
    }

    [Test]
    public void Scope_AppTokenAmongOtherScopes_IsNotTreatedAsAppToken()
    {
        var result = new PersonalAccessTokenScopesAuditRule(TestData.Snapshot()).Audit(TestData.Token(scope: "vso.code app_token"));

        result.AssertRuleResult<PatHasLimitedScopeReason>(Categories.Pats, Severities.Ok);
    }

    [Test]
    public void Scope_WhenScopeIsEmpty_IsNotTreatedAsAppToken()
    {
        var result = new PersonalAccessTokenScopesAuditRule(TestData.Snapshot()).Audit(TestData.Token(scope: string.Empty));

        result.AssertRuleResult<PatHasLimitedScopeReason>(Categories.Pats, Severities.Ok);
    }

    private static AdoExport.Auditing.Rules.RuleResult AuditExpiry(DateTimeOffset validFrom, DateTimeOffset validTo)
    {
        var token = TestData.Token(validFrom: validFrom, lifetime: validTo - validFrom);

        return new PersonalAccessTokenExpiryAuditRule(TestData.Snapshot()).Audit(token);
    }
}