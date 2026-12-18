using AdoExport.Api.Reports.Design;
using AdoExport.Api.Reports.Models;
using AdoExport.Api.Versioning;

using QuestPDF.Fluent;
using QuestPDF.Infrastructure;

namespace AdoExport.Api.Reports.Templates.Components.Layout;

public class AuditFooterComponent : IComponent
{
    private readonly AuditPdfModel _model;

    private readonly string _version;

    public AuditFooterComponent(AuditPdfModel model)
        : this(model, BuildInfo.CurrentVersion)
    {
    }

    public AuditFooterComponent(AuditPdfModel model, string version)
    {
        Guard.IsNotNull(model);
        Guard.IsNotNull(version);

        _model = model;
        _version = version;
    }

    /// <summary>
    /// The text that names the version in the footer, or nothing when there is none.
    /// </summary>
    internal static string? VersionLabel(string version)
        => string.IsNullOrWhiteSpace(version)
            ? null
            : $"{Properties.Reports.Footer_Version} {version.Trim()}";

    public void Compose(IContainer container)
    {
        container
            .PaddingTop(20)
            .Column(column =>
            {
                column
                    .Item()
                    .Row(row =>
                    {
                        row
                            .RelativeItem()
                            .Text(text =>
                            {
                                text
                                    .Hyperlink(Properties.Reports.AdoProductName, Properties.Reports.AuditorWebsiteUrl)
                                    .Style(Typography.HyperLink);

                                text.Span(" ");
                                text.Span(Properties.Reports.Cover_AProductBy);
                                text.Span(" ");

                                text
                                    .Hyperlink(Properties.Reports.ItTitans_CompanyName, Properties.Reports.ItTitans_WebsiteUrl)
                                    .Style(Typography
                                        .HyperLink
                                        .FontColor(ThemeColors.ItTitansBlue));
                            });

                        row
                            .ConstantItem(40)
                            .AlignRight()
                            .Text(text => text.CurrentPageNumber());
                    });

                column
                    .Item()
                    .PaddingTop(4)
                    .Text(text =>
                    {
                        text
                            .Span(Properties.Reports.Header_AuditedAt)
                            .Style(Typography.TextVerySmall)
                            .SemiBold();
                        text
                            .Span(" ")
                            .Style(Typography.TextVerySmall);
                        text
                            .Span(_model.Audit.CreatedAt.FormatToDateWithTime())
                            .Style(Typography.TextVerySmall);

                        // The version of the application that produced this report, so a
                        // finding can be traced to the release whose rules found it.
                        if (VersionLabel(_version) is { } versionLabel)
                        {
                            text
                                .Span($" | {versionLabel}")
                                .Style(Typography.TextVerySmall);
                        }
                    });
            });
    }
}