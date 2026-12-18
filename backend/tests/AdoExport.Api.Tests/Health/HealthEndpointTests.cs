using System.Net;
using System.Text.Json;

using AdoExport.Api.Tests.RateLimiting;

namespace AdoExport.Api.Tests.Health;

/// <summary>
/// Exercises /healthz through the real pipeline with rate limiting switched on.
/// </summary>
/// <remarks>
/// A platform probes the endpoint every few seconds from one address, so within ten
/// minutes it exceeds the global limit of 300 requests many times over. An instance that
/// answered 429 to its own probe would be restarted by the platform for being healthy.
/// </remarks>
public class HealthEndpointTests
{
    private const int GlobalPermitLimit = 300;

    [Test]
    public async Task AnswersEveryCallWithoutRateLimiting()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= GlobalPermitLimit + 1; attempt++)
        {
            var response = await client.GetAsync("/healthz");

            response
                .StatusCode
                .Should()
                .Be(HttpStatusCode.OK, $"call {attempt} of {GlobalPermitLimit + 1} must not be limited");
        }
    }

    [Test]
    public async Task DoesNotUseUpTheBudgetOfOtherEndpoints()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= GlobalPermitLimit + 1; attempt++)
        {
            await client.GetAsync("/healthz");
        }

        var other = await client.GetAsync("/api/version");

        other.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task TheGlobalLimitStillAppliesToEveryOtherEndpoint()
    {
        // Without this the case above would also pass in a pipeline that has no limiter
        // at all, and prove nothing about the exemption.
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        for (var attempt = 1; attempt <= GlobalPermitLimit; attempt++)
        {
            var response = await client.GetAsync("/api/version");

            response.StatusCode.Should().Be(HttpStatusCode.OK, $"call {attempt} is within the limit of {GlobalPermitLimit}");
        }

        var rejected = await client.GetAsync("/api/version");

        rejected.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    [Test]
    public async Task AnswersWithoutNamingAnyDependency()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/healthz");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/json");
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        json.RootElement.EnumerateObject().Select(property => property.Name).Should().Equal("status");
        json.RootElement.GetProperty("status").GetString().Should().Be("healthy");
    }

    [Test]
    public async Task IsNotCachedByIntermediaries()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/healthz");

        response.Headers.CacheControl.Should().NotBeNull();
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
    }

    [Test]
    public async Task AnswersAHeadRequestAsWell()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        var response = await client.SendAsync(new HttpRequestMessage(HttpMethod.Head, "/healthz"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task DoesNotRedirectAProbeThatCallsOverPlainHttp()
    {
        // The platform calls the container directly over HTTP. A redirect to HTTPS would
        // be followed by nothing and counted as a failed probe.
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("http://10.0.0.4:8080"),
        });

        var response = await client.GetAsync("/healthz");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Location.Should().BeNull();
    }

    [Test]
    public async Task OnlyAnswersTheExactPath()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/healthz/anything");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}