using AdoExport.Api.Configuration;
using AdoExport.Api.Services.Caching;

using Microsoft.Extensions.Options;

namespace AdoExport.Api.Tests.Services.Caching;

/// <summary>
/// How long a value stays in the cache is decided by <c>Caches:CacheExpiry</c> alone. The
/// caller does not pass a lifetime, and the interface offers no way to.
/// </summary>
public class InMemoryCachingServiceTests
{
    private static InMemoryCachingService Create(TimeSpan cacheExpiry)
        => new(Options.Create(new CacheConfiguration { CacheExpiry = cacheExpiry }));

    [Test]
    public async Task AValueIsKeptWhileTheConfiguredExpiryHasNotPassed()
    {
        var sut = Create(TimeSpan.FromMinutes(30));

        await sut.SetAsync("key", "value");

        (await sut.GetAsync<string>("key")).Should().Be("value");
    }

    [Test]
    public async Task AValueIsGoneOnceTheConfiguredExpiryHasPassed()
    {
        var sut = Create(TimeSpan.FromMilliseconds(100));

        await sut.SetAsync("key", "value");
        await Task.Delay(TimeSpan.FromMilliseconds(500));

        (await sut.GetAsync<string>("key")).Should().BeNull();
    }

    [Test]
    public async Task AnInvalidatedValueIsGone()
    {
        var sut = Create(TimeSpan.FromMinutes(30));
        await sut.SetAsync("key", "value");

        await sut.InvalidateAsync("key");

        (await sut.GetAsync<string>("key")).Should().BeNull();
    }

    [Test]
    public void ThrowsWhenTheKeyIsBlank()
    {
        var sut = Create(TimeSpan.FromMinutes(30));

        Assert.ThrowsAsync<ArgumentException>(() => sut.SetAsync<string>(" ", "value"));
        Assert.ThrowsAsync<ArgumentException>(() => sut.GetAsync<string>(" "));
        Assert.ThrowsAsync<ArgumentException>(() => sut.InvalidateAsync(" "));
    }

    [Test]
    public void ThrowsWithoutOptions()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryCachingService(null!));
    }
}
