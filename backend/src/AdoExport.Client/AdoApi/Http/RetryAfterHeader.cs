using System.Net.Http.Headers;

namespace AdoExport.Client.AdoApi.Http;

internal static class RetryAfterHeader
{
    /// <summary>
    /// Reads the wait a <c>Retry-After</c> header asks for, in either of its two forms: a number of
    /// seconds or a date.
    /// </summary>
    /// <returns>The wait, never negative, or null when the header is missing.</returns>
    public static TimeSpan? Read(HttpResponseHeaders headers, DateTimeOffset now)
    {
        var retryAfter = headers.RetryAfter;
        if (retryAfter is null)
        {
            return null;
        }

        // The header class guarantees that one of the two forms is set.
        var wait = retryAfter.Delta ?? (retryAfter.Date!.Value - now);

        return wait < TimeSpan.Zero ? TimeSpan.Zero : wait;
    }
}
