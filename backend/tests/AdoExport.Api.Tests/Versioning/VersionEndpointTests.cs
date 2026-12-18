using System.Net;
using System.Text.Json;

using AdoExport.Api.Tests.RateLimiting;
using AdoExport.Api.Versioning;

namespace AdoExport.Api.Tests.Versioning;

/// <summary>
/// Exercises GET /api/version through the real pipeline.
/// </summary>
public class VersionEndpointTests
{
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";

    private static async Task<JsonElement> GetVersionAsync(string? sourceCommit)
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3, sourceCommit: sourceCommit);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/version");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl.Should().NotBeNull();
        response.Headers.CacheControl!.NoStore.Should().BeTrue("a cached answer would name the release deployed before");

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();
    }

    [Test]
    public async Task ReportsTheVersionOfTheAssemblyAndTheCommitOfTheImage()
    {
        var json = await GetVersionAsync(Commit);

        json.GetProperty("version").GetString().Should().Be(BuildInfo.CurrentVersion);
        json.GetProperty("commit").GetString().Should().Be(Commit);
    }

    [Test]
    public async Task ReportsNullForTheCommitOfABuildWithoutOne()
    {
        var json = await GetVersionAsync(sourceCommit: null);

        json.GetProperty("commit").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [TestCase("")]
    [TestCase("   ")]
    [TestCase("$(Build.SourceVersion)")]
    public async Task ReportsNullForACommitThatIsNotAHash(string value)
    {
        var json = await GetVersionAsync(value);

        json.GetProperty("commit").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Test]
    public async Task ReportsNothingBesidesVersionAndCommit()
    {
        var json = await GetVersionAsync(Commit);

        json.EnumerateObject().Select(property => property.Name).Should().BeEquivalentTo("version", "commit");
    }
}