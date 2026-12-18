using AdoExport.Api.Reports.Models;
using AdoExport.Api.Reports.Templates.Components.Layout;

namespace AdoExport.Api.Tests.Reports;

/// <summary>
/// The footer names the version of the application that produced the report.
/// </summary>
/// <remarks>
/// The text of a PDF page is glyph encoded and cannot be read back, see
/// <see cref="PdfInspector" />. The wording is asserted on the label the footer is built
/// from. The rendering is asserted on size, with a margin: the same footer renders to sizes
/// that differ by up to about 100 bytes when tests run in parallel, while the version adds
/// well over a thousand.
/// </remarks>
[TestFixture]
public class FooterVersionTests
{
    private const int MinimumGrowth = 500;

    private AuditPdfModel _model = null!;

    [SetUp]
    public void CreateModel() => _model = ReportTestData.CreateFullModel();

    private byte[] Render(AuditFooterComponent footer) => ReportRenderer.RenderComponent(footer);

    [Test]
    public void TheLabelNamesTheVersion()
    {
        AuditFooterComponent.VersionLabel("1.6.0").Should().Be("Version 1.6.0");
    }

    [Test]
    public void TheLabelIgnoresSurroundingWhitespace()
    {
        AuditFooterComponent.VersionLabel(" 1.6.0 ").Should().Be("Version 1.6.0");
    }

    [TestCase("")]
    [TestCase("   ")]
    public void ThereIsNoLabelWithoutAVersion(string version)
    {
        AuditFooterComponent.VersionLabel(version).Should().BeNull();
    }

    [Test]
    public void TheFooterGrowsWhenItShowsAVersion()
    {
        var without = Render(new AuditFooterComponent(_model, string.Empty));
        var with = Render(new AuditFooterComponent(_model, "1.6.0"));

        (with.Length - without.Length).Should().BeGreaterThan(MinimumGrowth);
    }

    [Test]
    public void TheDefaultFooterShowsTheVersionOfTheApplication()
    {
        var without = Render(new AuditFooterComponent(_model, string.Empty));
        var byDefault = Render(new AuditFooterComponent(_model));

        (byDefault.Length - without.Length).Should().BeGreaterThan(MinimumGrowth);
    }

    [Test]
    public void TheFooterRejectsAMissingVersion()
    {
        Assert.Throws<ArgumentNullException>(() => new AuditFooterComponent(_model, null!));
    }
}