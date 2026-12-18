using System.Net;

using AdoExport.Api.Tests.RateLimiting;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AdoExport.Api.Tests.Hosting;

/// <summary>
/// The containers listen on plain HTTP and TLS ends at the hosting platform, so the
/// application must answer a plain HTTP request itself and never answer it with a redirect.
/// </summary>
public class PlainHttpTests
{
    private static readonly WebApplicationFactoryClientOptions PlainHttpClient = new()
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("http://10.0.0.4:8080"),
    };

    [Test]
    public async Task AnApiRouteIsAnsweredOverPlainHttpAndNotRedirected()
    {
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3);
        using var client = factory.CreateClient(PlainHttpClient);

        var response = await client.GetAsync("/api/version");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.Location.Should().BeNull();
    }

    [Test]
    public async Task APlainHttpRequestLeavesNoWarningAboutAMissingHttpsPort()
    {
        var log = new LogCapture();
        using var factory = new RateLimitedApiFactory(mailPermitLimit: 3)
            .WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<ILoggerProvider>(log)));
        using var client = factory.CreateClient(PlainHttpClient);

        await client.GetAsync("/api/version");

        log.Warnings.Should().BeEmpty();
    }

    private sealed class LogCapture : ILoggerProvider
    {
        private readonly List<string> _warnings = [];

        public IReadOnlyList<string> Warnings
        {
            get
            {
                lock (_warnings)
                {
                    return [.. _warnings];
                }
            }
        }

        public ILogger CreateLogger(string categoryName) => new CaptureLogger(categoryName, _warnings);

        public void Dispose()
        {
        }

        private sealed class CaptureLogger(string category, List<string> warnings) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel < LogLevel.Warning)
                {
                    return;
                }

                lock (warnings)
                {
                    warnings.Add($"{category}: {formatter(state, exception)}");
                }
            }
        }
    }
}
