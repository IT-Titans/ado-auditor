using AdoExport.Api.Formatters;

namespace AdoExport.Api.Tests.Formatters;

[TestFixture]
public class DateTimeFormatExtensionsTests
{
    private static IEnumerable<TestCaseData> FormatForFrontendTestCases()
    {
        yield return new TestCaseData(new DateTime(2021, 02, 03, 04, 05, 06))
            .Returns("2021-02-03 04:05:06Z");

        yield return new TestCaseData(new DateTime(2025, 08, 08, 08, 56, 31))
            .Returns("2025-08-08 08:56:31Z");

        yield return new TestCaseData(new DateTime(2025, 08, 08, 08, 56, 31, DateTimeKind.Utc))
            .Returns("2025-08-08 08:56:31Z");
    }

    [TestCaseSource(nameof(FormatForFrontendTestCases))]
    public string FormatForFrontend_FormatsDateTimeAsExpected(DateTime dateTime)
    {
        return dateTime.FormatForFrontend();
    }

    [Test]
    public void FormatForFrontend_ConvertsALocalTimeToUtcBeforeItAppendsTheZ()
    {
        // The same instant as 08:56:31 UTC, expressed in the time zone of the machine the test runs on.
        var local = new DateTimeOffset(2025, 08, 08, 10, 56, 31, TimeSpan.FromHours(2)).LocalDateTime;

        local.Kind.Should().Be(DateTimeKind.Local);
        local.FormatForFrontend().Should().Be("2025-08-08 08:56:31Z");
    }

    [Test]
    [SetCulture("ar-SA")]
    public void FormatForFrontend_IgnoresTheCultureOfTheServer()
    {
        new DateTime(2025, 08, 08, 08, 56, 31, DateTimeKind.Utc).FormatForFrontend().Should().Be("2025-08-08 08:56:31Z");
    }
}