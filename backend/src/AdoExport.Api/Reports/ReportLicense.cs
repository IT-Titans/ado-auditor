using QuestPDF.Infrastructure;

namespace AdoExport.Api.Reports;

/// <summary>
/// The one place that sets the QuestPDF licence.
/// </summary>
/// <remarks>
/// QuestPDF refuses to render before a licence is chosen, and the choice is a process-wide
/// setting. It belongs to the start of the application and not to a service that is created
/// for every request. Code that renders without the application host, such as the tests,
/// calls the same method.
/// </remarks>
public static class ReportLicense
{
    /// <summary>
    /// Selects the QuestPDF Community licence.
    /// </summary>
    public static void AcceptCommunityLicense() => QuestPDF.Settings.License = LicenseType.Community;
}
