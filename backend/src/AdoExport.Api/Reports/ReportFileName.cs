using System.Globalization;
using System.Text.RegularExpressions;

using AdoExport.Api.Formatters;

namespace AdoExport.Api.Reports;

/// <summary>
/// Builds the name under which a report is downloaded. It is kept apart from the document title, because the title may
/// hold characters that a file name must not.
/// </summary>
public static partial class ReportFileName
{
    /// <summary>
    /// The most characters of the organization name that go into the file name.
    /// </summary>
    public const int MaxOrganizationNameLength = 64;

    /// <summary>
    /// Creates a file name such as <c>Security Audit Contoso 2026-03-14_1200.pdf</c>.
    /// </summary>
    /// <param name="organizationName">The audited organization. Every character other than the ASCII letters and digits, space, dot, underscore and hyphen is replaced by an underscore.</param>
    /// <param name="createdAt">The time the audit was created. It is converted to UTC.</param>
    public static string Create(string? organizationName, DateTime createdAt)
    {
        var organization = InvalidCharacters().Replace(organizationName ?? string.Empty, "_");
        if (organization.Length > MaxOrganizationNameLength)
        {
            organization = organization[..MaxOrganizationNameLength];
        }

        organization = organization.Trim();

        var timestamp = createdAt.AsUtc().ToString("yyyy-MM-dd_HHmm", CultureInfo.InvariantCulture);
        var prefix = organization.Length == 0 ? "Security Audit" : $"Security Audit {organization}";

        return $"{prefix} {timestamp}.pdf";
    }

    [GeneratedRegex("[^A-Za-z0-9 ._-]")]
    private static partial Regex InvalidCharacters();
}