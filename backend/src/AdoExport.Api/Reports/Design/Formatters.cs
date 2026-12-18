using System.Globalization;

using AdoExport.Api.Formatters;

namespace AdoExport.Api.Reports.Design;

public static class Formatters
{
    /// <summary>
    /// Formats the given <paramref name="dateTime" /> as UTC in the invariant culture, so a report reads the same
    /// whatever the time zone and the culture of the server are.<br />
    /// The format is: 2009-06-15T13:45:30Z -> 2009-06-15 13:45 UTC
    /// </summary>
    /// <param name="dateTime">The date time to format.</param>
    /// <returns>A displayable string.</returns>
    public static string FormatToDateWithTime(this DateTime dateTime)
        => dateTime.AsUtc().ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
}