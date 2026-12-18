using System.Net;

namespace AdoExport.Client.AdoApi;

/// <summary>
/// Azure DevOps kept answering with 429 after the allowed retries, or asked for a longer wait than
/// the client is willing to spend.
/// </summary>
public sealed class AdoThrottledException : HttpRequestException
{
    public AdoThrottledException(TimeSpan? retryAfter)
        : base("Azure DevOps is throttling the requests", null, HttpStatusCode.TooManyRequests)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// Gets the wait Azure DevOps asked for, when it named one.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}
