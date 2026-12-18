using AdoExport.Client.AdoApi;

using FluentValidation;

using JetBrains.Annotations;

namespace AdoExport.Api.Configuration;

[UsedImplicitly(Reason = "Registered to the DI automatically")]
public class AdoApiConfigurationValidator : AbstractValidator<AdoApiConfiguration>
{
    /// <summary>
    /// The highest accepted degree of parallelism. Azure DevOps throttles per user, so more than this only
    /// turns into 429 answers.
    /// </summary>
    public const int MaximumDegreeOfParallelism = 32;

    /// <summary>
    /// The highest accepted number of retries.
    /// </summary>
    public const int MaximumRetries = 10;

    /// <summary>
    /// The longest accepted total wait. The HTTP client gives up after 100 seconds and counts the waits,
    /// so a total close to that would turn throttling into a timeout.
    /// </summary>
    public static readonly TimeSpan MaximumTotalRetryWait = TimeSpan.FromSeconds(60);

    public AdoApiConfigurationValidator()
    {
        // Zero or fewer would stop an audit before it sent a request. Unbounded is not offered on purpose.
        RuleFor(x => x.MaxDegreeOfParallelism).InclusiveBetween(1, MaximumDegreeOfParallelism);

        // Zero retries is a legitimate way to switch retrying off.
        RuleFor(x => x.MaxRetries).InclusiveBetween(0, MaximumRetries);

        RuleFor(x => x.RetryBaseDelay).GreaterThan(TimeSpan.Zero);

        RuleFor(x => x.MaxRetryDelay)
            .GreaterThanOrEqualTo(x => x.RetryBaseDelay)
            .LessThanOrEqualTo(MaximumTotalRetryWait);

        RuleFor(x => x.MaxTotalRetryWait)
            .GreaterThanOrEqualTo(x => x.MaxRetryDelay)
            .LessThanOrEqualTo(MaximumTotalRetryWait);
    }
}
