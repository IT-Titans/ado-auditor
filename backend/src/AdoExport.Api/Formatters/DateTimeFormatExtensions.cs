using System.Globalization;

namespace AdoExport.Api.Formatters;

public static class DateTimeFormatExtensions
{
    /// <summary>
    /// Formats the given <paramref name="dateTime" /> in a unified format that can be processed by the frontend.
    /// The value is converted to UTC first, so the trailing <c>Z</c> is true whatever the time zone of the server is.
    /// </summary>
    public static string FormatForFrontend(this DateTime dateTime)
    {
        Guard.IsNotNull(dateTime);

        return dateTime.AsUtc().ToString("u", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Returns the instant of <paramref name="dateTime" /> as a UTC value.
    /// </summary>
    /// <remarks>
    /// A value of unspecified kind is taken to be UTC already, because that is what the audit data holds: Azure DevOps
    /// reports its times in UTC. <see cref="DateTime.ToUniversalTime" /> would read such a value as local time and move it
    /// by the offset of the server.
    /// </remarks>
    internal static DateTime AsUtc(this DateTime dateTime) => dateTime.Kind switch
    {
        DateTimeKind.Local => dateTime.ToUniversalTime(),
        DateTimeKind.Utc => dateTime,
        _ => DateTime.SpecifyKind(dateTime, DateTimeKind.Utc),
    };
}