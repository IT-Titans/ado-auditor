using FluentResults;

namespace AdoExport.Client.AdoApi.Errors;

/// <summary>
/// Azure DevOps is throttling the audit and did not recover within the allowed retries.
/// </summary>
public class AdoThrottledError : Error
{
    public AdoThrottledError(TimeSpan? retryAfter, string message)
        : base(message)
    {
        RetryAfter = retryAfter;
    }

    public AdoThrottledError(TimeSpan? retryAfter, string message, IError causedBy)
        : base(message, causedBy)
    {
        RetryAfter = retryAfter;
    }

    /// <summary>
    /// Gets the wait Azure DevOps asked for, when it named one.
    /// </summary>
    public TimeSpan? RetryAfter { get; }
}
