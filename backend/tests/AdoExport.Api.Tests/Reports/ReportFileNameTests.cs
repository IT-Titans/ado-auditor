using AdoExport.Api.Reports;

namespace AdoExport.Api.Tests.Reports;

[TestFixture]
public class ReportFileNameTests
{
    private const string ValidFileName = @"^[A-Za-z0-9 ._-]+\.pdf$";

    private static readonly DateTime CreatedAt = new(2026, 3, 14, 9, 30, 0, DateTimeKind.Utc);

    [Test]
    public void NamesTheOrganizationAndTheUtcTimeTheAuditWasCreated()
    {
        ReportFileName.Create("Contoso", CreatedAt).Should().Be("Security Audit Contoso 2026-03-14_0930.pdf");
    }

    [Test]
    public void ConvertsALocalCreationTimeToUtc()
    {
        // The same instant as 09:30 UTC, expressed in the time zone of the machine the test runs on.
        var local = new DateTimeOffset(2026, 3, 14, 10, 30, 0, TimeSpan.FromHours(1)).LocalDateTime;

        ReportFileName.Create("Contoso", local).Should().EndWith(" 2026-03-14_0930.pdf");
    }

    [Test]
    [SetCulture("ar-SA")]
    public void IgnoresTheCultureOfTheServer()
    {
        ReportFileName.Create("Contoso", CreatedAt).Should().Be("Security Audit Contoso 2026-03-14_0930.pdf");
    }

    [TestCase(@"..\..\Windows\evil")]
    [TestCase("../../etc/passwd")]
    [TestCase("a:b*c?d\"e<f>g|h")]
    [TestCase("Straße ä ö ü")]
    [TestCase("tab\tand\nnewline\0nul")]
    [TestCase("emoji \U0001F600")]
    [TestCase("CON")]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase(null)]
    public void YieldsAValidFileNameForAnyOrganizationName(string? organizationName)
    {
        var fileName = ReportFileName.Create(organizationName, CreatedAt);

        fileName.Should().MatchRegex(ValidFileName);
        fileName.Should().StartWith("Security Audit ").And.EndWith(" 2026-03-14_0930.pdf");
        fileName.Should().NotContain("  ");
    }

    [Test]
    public void ReplacesEveryInvalidCharacterWithAnUnderscore()
    {
        ReportFileName.Create("a/b\\c:d", CreatedAt).Should().Be("Security Audit a_b_c_d 2026-03-14_0930.pdf");
    }

    [Test]
    public void LimitsTheLengthOfTheOrganizationName()
    {
        var fileName = ReportFileName.Create(new string('x', 500), CreatedAt);

        fileName.Should().Be($"Security Audit {new string('x', ReportFileName.MaxOrganizationNameLength)} 2026-03-14_0930.pdf");
        fileName.Length.Should().BeLessThan(120);
    }

    [Test]
    public void DoesNotLeaveASpaceBeforeTheTimestampWhenTheLimitCutsAfterASpace()
    {
        var name = new string('x', ReportFileName.MaxOrganizationNameLength - 1) + " tail";

        ReportFileName.Create(name, CreatedAt).Should().NotContain("  ");
    }
}