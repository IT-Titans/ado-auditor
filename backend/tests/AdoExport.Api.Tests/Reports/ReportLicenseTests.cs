using AdoExport.Api.Reports;
using AdoExport.Api.Reports.DataSources;
using AdoExport.Api.Services;
using AdoExport.Api.Tests.RateLimiting;

using QuestPDF.Infrastructure;

namespace AdoExport.Api.Tests.Reports;

/// <summary>
/// The QuestPDF licence is a process-wide setting. These cases reset it, so they must not
/// run next to tests that render a PDF.
/// </summary>
[NonParallelizable]
public class ReportLicenseTests
{
    [Test]
    public void StartingTheApplicationSelectsTheCommunityLicense()
    {
        QuestPDF.Settings.License = null;

        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        _ = factory.Services;

        QuestPDF.Settings.License.Should().Be(LicenseType.Community);
    }

    [Test]
    public void CreatingTheReportServiceLeavesTheLicenseAlone()
    {
        QuestPDF.Settings.License = null;

        _ = new PdfReportService(
            new ScopedAuditKeyBearer(),
            Mock.Of<IAuditReportDataSource>(),
            model => ReportRenderer.CreateDocument(model));

        QuestPDF.Settings.License.Should().BeNull();

        // Whatever runs after this fixture renders with the licence it expects.
        ReportLicense.AcceptCommunityLicense();
    }
}
