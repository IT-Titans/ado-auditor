using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Http;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AdoExport.Client.Tests.Support;

internal static class AdoApiClientFactory
{
    public const string Organization = "contoso";

    public const string Pat = "s3cret-pat-value";

    public static AdoApiClient Create(
        HttpMessageHandler handler,
        string organization = Organization,
        string pat = Pat,
        AdoApiConfiguration? configuration = null)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory
            .Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(handler, disposeHandler: false));

        var config = new Mock<IClientConfigProvider>();
        config
            .Setup(c => c.GetConfigAsync())
            .ReturnsAsync(new ClientConfig { OrganizationName = organization, Pat = pat });

        return new AdoApiClient(
            NullLogger<AdoApiClient>.Instance,
            factory.Object,
            config.Object,
            Options.Create(configuration ?? new AdoApiConfiguration()));
    }

    /// <summary>
    /// Creates a client whose requests pass through the retry handler for throttled requests, the way they do in
    /// the application.
    /// </summary>
    /// <param name="inner">What answers once the handler has sent the request on.</param>
    /// <param name="configuration">The settings, or the defaults.</param>
    /// <param name="delay">What replaces the wait before a retry. By default there is no wait.</param>
    /// <param name="logger">Receives what the handler logs.</param>
    public static AdoApiClient CreateWithRetries(
        HttpMessageHandler inner,
        AdoApiConfiguration? configuration = null,
        Func<TimeSpan, CancellationToken, Task>? delay = null,
        ILogger<ThrottlingRetryHandler>? logger = null)
    {
        configuration ??= new AdoApiConfiguration();

        var retry = new ThrottlingRetryHandler(
            logger ?? NullLogger<ThrottlingRetryHandler>.Instance,
            Options.Create(configuration),
            TimeProvider.System,
            delay ?? ((_, _) => Task.CompletedTask))
        {
            InnerHandler = inner,
        };

        return Create(retry, configuration: configuration);
    }

    public static string UserJson(string descriptor, string metaType = "member")
        => $$"""{"subjectKind":"user","metaType":"{{metaType}}","descriptor":"{{descriptor}}","displayName":"User {{descriptor}}"}""";

    public static string GroupJson(string descriptor)
        => $$"""{"subjectKind":"group","descriptor":"{{descriptor}}","displayName":"Group {{descriptor}}"}""";
}
