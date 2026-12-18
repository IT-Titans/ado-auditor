namespace AdoExport.Client.AdoApi.Helpers;

public static class UrlSegment
{
    /// <summary>
    /// Escapes a value so that it stays one segment of a URL path, whatever it contains.
    /// </summary>
    /// <remarks>
    /// <see cref="Uri.EscapeDataString(string)" /> leaves dots alone, and <see cref="Uri" /> resolves a segment of
    /// <c>.</c> or <c>..</c> against the path before the request is sent. Such a value is refused instead.
    /// </remarks>
    /// <exception cref="ArgumentException">The value is empty, blank, <c>.</c> or <c>..</c>.</exception>
    public static string Escape(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);

        if (value is "." or "..")
        {
            throw new ArgumentException("A path segment of dots would change the path of the request.", nameof(value));
        }

        return Uri.EscapeDataString(value);
    }
}
