namespace AdoExport.Client.AdoApi;

/// <summary>
/// Settings for the way the service talks to the Azure DevOps APIs.
/// </summary>
public sealed class AdoApiConfiguration
{
    public const string ConfigurationSectionName = "AdoApi";

    /// <summary>
    /// Gets how many requests one audit may have in flight at the same time.
    /// </summary>
    /// <remarks>
    /// Azure DevOps throttles per user and organization, and the audited organization pays for every
    /// request with its own budget. A small number keeps one audit from using that budget up. It also
    /// bounds the work the loops over users and tokens put on this process.
    /// </remarks>
    public int MaxDegreeOfParallelism { get; init; } = 4;

    /// <summary>
    /// Gets how often a request that was answered with 429 is sent again. Zero turns retrying off.
    /// </summary>
    public int MaxRetries { get; init; } = 3;

    /// <summary>
    /// Gets the wait before the first retry when Azure DevOps names no wait of its own. It doubles with
    /// every further retry.
    /// </summary>
    public TimeSpan RetryBaseDelay { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets the longest single wait. When Azure DevOps asks for more, the request is not retried and
    /// the caller is told to come back after the wait Azure DevOps named.
    /// </summary>
    public TimeSpan MaxRetryDelay { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Gets the longest time one request may spend waiting for retries in total. It has to stay well
    /// below the timeout of the HTTP client, which also counts the waits.
    /// </summary>
    public TimeSpan MaxTotalRetryWait { get; init; } = TimeSpan.FromSeconds(40);
}
