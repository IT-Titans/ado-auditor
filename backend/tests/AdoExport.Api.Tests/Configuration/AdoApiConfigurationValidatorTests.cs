using AdoExport.Api.Configuration;
using AdoExport.Client.AdoApi;

namespace AdoExport.Api.Tests.Configuration;

public class AdoApiConfigurationValidatorTests
{
    private readonly AdoApiConfigurationValidator _validator = new();

    [Test]
    public void AcceptsTheDefaults()
    {
        // The section may be missing from configuration entirely, in which case binding produces this object.
        // ValidateOnStart is in play, so defaults that did not validate would keep the application from starting.
        _validator.Validate(new AdoApiConfiguration()).IsValid.Should().BeTrue();
    }

    [Test]
    public void KeepsTheDefaultWaitsInsideTheTimeoutOfTheHttpClient()
    {
        // The HTTP client gives up after 100 seconds, and that time includes the waits for retries.
        var configuration = new AdoApiConfiguration();

        configuration.MaxTotalRetryWait.Should().BeLessThan(TimeSpan.FromSeconds(100));
        configuration.MaxRetryDelay.Should().BeLessThanOrEqualTo(configuration.MaxTotalRetryWait);
    }

    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(AdoApiConfigurationValidator.MaximumDegreeOfParallelism + 1)]
    public void RejectsADegreeOfParallelismOutsideTheAcceptedRange(int degree)
    {
        _validator.Validate(new AdoApiConfiguration { MaxDegreeOfParallelism = degree }).IsValid.Should().BeFalse();
    }

    [TestCase(1)]
    [TestCase(AdoApiConfigurationValidator.MaximumDegreeOfParallelism)]
    public void AcceptsTheLimitsOfTheDegreeOfParallelism(int degree)
    {
        _validator.Validate(new AdoApiConfiguration { MaxDegreeOfParallelism = degree }).IsValid.Should().BeTrue();
    }

    [Test]
    public void AcceptsZeroRetriesAsAWayToSwitchRetryingOff()
    {
        _validator.Validate(new AdoApiConfiguration { MaxRetries = 0 }).IsValid.Should().BeTrue();
    }

    [TestCase(-1)]
    [TestCase(AdoApiConfigurationValidator.MaximumRetries + 1)]
    public void RejectsANumberOfRetriesOutsideTheAcceptedRange(int retries)
    {
        _validator.Validate(new AdoApiConfiguration { MaxRetries = retries }).IsValid.Should().BeFalse();
    }

    [Test]
    public void RejectsABaseDelayOfZero()
    {
        _validator.Validate(new AdoApiConfiguration { RetryBaseDelay = TimeSpan.Zero }).IsValid.Should().BeFalse();
    }

    [Test]
    public void RejectsABaseDelayAboveTheLongestWait()
    {
        var configuration = new AdoApiConfiguration
        {
            RetryBaseDelay = TimeSpan.FromSeconds(30),
            MaxRetryDelay = TimeSpan.FromSeconds(20),
        };

        _validator.Validate(configuration).IsValid.Should().BeFalse();
    }

    [Test]
    public void RejectsALongestWaitAboveTheTotalWait()
    {
        var configuration = new AdoApiConfiguration
        {
            MaxRetryDelay = TimeSpan.FromSeconds(30),
            MaxTotalRetryWait = TimeSpan.FromSeconds(20),
        };

        _validator.Validate(configuration).IsValid.Should().BeFalse();
    }

    [Test]
    public void RejectsWaitsLongerThanTheHttpClientWouldSurvive()
    {
        var tooLong = AdoApiConfigurationValidator.MaximumTotalRetryWait + TimeSpan.FromSeconds(1);

        _validator.Validate(new AdoApiConfiguration { MaxRetryDelay = tooLong, MaxTotalRetryWait = tooLong }).IsValid.Should().BeFalse();
        _validator.Validate(new AdoApiConfiguration { MaxTotalRetryWait = tooLong }).IsValid.Should().BeFalse();
    }
}
