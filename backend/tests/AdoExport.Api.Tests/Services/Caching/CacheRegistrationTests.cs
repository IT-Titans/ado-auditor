using AdoExport.Api.Services;
using AdoExport.Api.Services.Caching;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AdoExport.Api.Tests.Services.Caching;

/// <summary>
/// What the application registers as its caches.
/// </summary>
/// <remarks>
/// Until December 2026 a setting could move the collected audit data into Redis. The option
/// is gone, and what we tell visitors relies on that: an audit is held in the memory of the
/// process and nowhere else. These cases fail when a second store finds its way back in.
/// </remarks>
public class CacheRegistrationTests
{
    [Test]
    public void TheOnlyStoreIsTheMemoryOfTheProcess()
    {
        using var factory = new ApiFactory();

        var stores = factory.Services.GetServices<ICachingService>();

        stores.Should().ContainSingle().Which.Should().BeOfType<InMemoryCachingService>();
    }

    [TestCase("Redis")]
    [TestCase("Memory")]
    public void ASettingLeftOverFromTheRedisOptionChangesNothing(string cacheType)
    {
        // An App Service may still carry the settings that used to choose the store. The
        // application has to start with them and must not act on them.
        using var factory = new ApiFactory(new Dictionary<string, string?>
        {
            ["Caches:CacheType"] = cacheType,
            ["RedisCache:Configuration"] = "redis:6379",
        });

        var stores = factory.Services.GetServices<ICachingService>();

        stores.Should().ContainSingle().Which.Should().BeOfType<InMemoryCachingService>();
    }

    [Test]
    public async Task TheCachesShareTheStoreWithoutSeeingEachOthersEntries()
    {
        using var factory = new ApiFactory();
        var key = Guid.NewGuid().ToString();

        await factory.Services
            .GetRequiredService<IUserDataCache>()
            .SetAsync(key, new UserCredentials("my-organization", "protected-token"));

        // The audit id is the key in all three caches. Only the prefix each cache puts in
        // front of it keeps the credentials from being read as something else.
        (await factory.Services.GetRequiredService<IAuditCache>().GetAsync(key)).Should().BeNull();
        (await factory.Services.GetRequiredService<ICreateAuditDataCache>().GetAsync(key)).Should().BeNull();
        (await factory.Services.GetRequiredService<IUserDataCache>().GetAsync(key)).Should().NotBeNull();
    }

    private sealed class ApiFactory : WebApplicationFactory<Program>
    {
        private readonly Dictionary<string, string?> _additionalSettings;

        public ApiFactory(Dictionary<string, string?>? additionalSettings = null)
        {
            _additionalSettings = additionalSettings ?? [];
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                // Options are validated on start, so the receivers have to be present.
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Feedback:Receiver"] = "feedback@example.com",
                    ["Contact:Receiver"] = "contact@example.com",
                    ["UserConsent:Receiver"] = "consent@example.com",
                    ["AuditLogs:Receiver"] = "auditlogs@example.com",
                    ["ErrorReports:Receiver"] = "errors@example.com",
                    ["AzureCommunicationService:ConnectionString"] = "endpoint=https://example.communication.azure.com/;accesskey=dGVzdA==",
                });

                configuration.AddInMemoryCollection(_additionalSettings);
            });
        }
    }
}
