using System.Net;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AdoExport.Client.AdoApi.Http;

/// <summary>
/// Sends a request again when Azure DevOps answers 429, after the wait it asked for in
/// <c>Retry-After</c>.
/// </summary>
/// <remarks>
/// Retrying is bounded three ways: by count, by the longest single wait and by the total wait. When
/// the next wait would break one of the bounds the 429 answer is handed on unchanged, so that the
/// caller sees what Azure DevOps said. A cancellation ends the handler at once, during the wait as
/// well, and is never retried. Only 429 is retried; only requests without a body, which can be
/// copied safely, are retried at all. Nothing that identifies the caller is logged: not the headers
/// and not the query string.
/// </remarks>
public sealed class ThrottlingRetryHandler : DelegatingHandler
{
    private readonly ILogger<ThrottlingRetryHandler> _logger;

    private readonly AdoApiConfiguration _configuration;

    private readonly TimeProvider _timeProvider;

    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public ThrottlingRetryHandler(
        ILogger<ThrottlingRetryHandler> logger,
        IOptions<AdoApiConfiguration> options)
        : this(logger, options, TimeProvider.System, Task.Delay)
    {
    }

    /// <summary>
    /// Lets a test decide what time it is and replace the real wait.
    /// </summary>
    internal ThrottlingRetryHandler(
        ILogger<ThrottlingRetryHandler> logger,
        IOptions<AdoApiConfiguration> options,
        TimeProvider timeProvider,
        Func<TimeSpan, CancellationToken, Task> delay)
    {
        Guard.IsNotNull(logger);
        Guard.IsNotNull(options);
        Guard.IsNotNull(timeProvider);
        Guard.IsNotNull(delay);

        _logger = logger;
        _configuration = options.Value;
        _timeProvider = timeProvider;
        _delay = delay;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var current = request;
        var totalWait = TimeSpan.Zero;

        for (var retry = 0; ; retry++)
        {
            var response = await base.SendAsync(current, cancellationToken).ConfigureAwait(false);

            if (response.StatusCode != HttpStatusCode.TooManyRequests
                || retry >= _configuration.MaxRetries
                || request.Content is not null)
            {
                return response;
            }

            var wait = RetryAfterHeader.Read(response.Headers, _timeProvider.GetUtcNow())
                       ?? _configuration.RetryBaseDelay * Math.Pow(2, retry);

            if (wait > _configuration.MaxRetryDelay || totalWait + wait > _configuration.MaxTotalRetryWait)
            {
                _logger.LogWarning(
                    "Azure DevOps asked for a wait of {Wait} after {Retries} retries, which is more than allowed. Giving up",
                    wait,
                    retry);
                return response;
            }

            response.Dispose();

            _logger.LogInformation(
                "Azure DevOps answered 429, retry {Retry} of {MaxRetries} after {Wait}",
                retry + 1,
                _configuration.MaxRetries,
                wait);

            await _delay(wait, cancellationToken).ConfigureAwait(false);
            totalWait += wait;

            current = Copy(request);
        }
    }

    /// <summary>
    /// A request message cannot be sent twice, so every retry goes out as a copy.
    /// </summary>
    private static HttpRequestMessage Copy(HttpRequestMessage request)
    {
        var copy = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version,
            VersionPolicy = request.VersionPolicy,
        };

        foreach (var header in request.Headers)
        {
            copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        return copy;
    }
}
