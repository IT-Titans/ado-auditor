using AdoExport.Api.Configuration;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace AdoExport.Api.Tests.Hosting;

/// <summary>
/// The case <see cref="StartGate" /> exists for, made to happen every time: the thread of the
/// test is late, and the application has all the time it wants to fail and dispose its
/// services first.
/// </summary>
/// <remarks>
/// Without the gate the first test gets an <see cref="ObjectDisposedException" /> every time;
/// that was tried on 18 December 2026 with ASP.NET Core 10.
/// </remarks>
public class StartGateTests
{
    private static readonly TimeSpan Late = TimeSpan.FromMilliseconds(500);

    [Test]
    public void AFailingStartIsSeenWithItsReasonEvenWhenTheTestIsLate()
    {
        using var factory = new LateFactory();

        FluentActions
            .Invoking(() => factory.Services)
            .Should()
            .Throw<OptionsValidationException>()
            .Which.OptionsType.Should().Be(typeof(CacheConfiguration));
    }

    [Test]
    public void AStartThatSucceedsIsNotHeldBack()
    {
        using var factory = new LateFactory(cacheExpiry: "00:30:00");

        factory.Services.GetRequiredService<IOptions<CacheConfiguration>>().Value.CacheExpiry
            .Should().Be(TimeSpan.FromMinutes(30));
    }

    private sealed class LateFactory(string cacheExpiry = "00:00:00") : WebApplicationFactory<Program>
    {
        private readonly StartGate _gate = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Feedback:Sender"] = "DoNotReply@example.com",
                    ["Feedback:Receiver"] = "feedback@example.com",
                    ["Contact:Sender"] = "DoNotReply@example.com",
                    ["Contact:Receiver"] = "contact@example.com",
                    ["UserConsent:Sender"] = "DoNotReply@example.com",
                    ["UserConsent:Receiver"] = "consent@example.com",
                    ["AuditLogs:Sender"] = "DoNotReply@example.com",
                    ["AuditLogs:Receiver"] = "auditlogs@example.com",
                    ["ErrorReports:Sender"] = "DoNotReply@example.com",
                    ["ErrorReports:Receiver"] = "errors@example.com",
                    ["AzureCommunicationService:ConnectionString"] = "endpoint=https://example.communication.azure.com/;accesskey=dGVzdA==",
                    ["Caches:CacheExpiry"] = cacheExpiry,
                }));

            builder.ConfigureTestServices(_gate.Register);
        }

        protected override IHost CreateHost(IHostBuilder builder) => _gate.Start(new LateHostBuilder(builder, Late));
    }

    /// <summary>
    /// Hands the host over only after a pause, which is what a busy machine does to the
    /// thread of the test.
    /// </summary>
    private sealed class LateHostBuilder(IHostBuilder inner, TimeSpan pause) : IHostBuilder
    {
        public IDictionary<object, object> Properties => inner.Properties;

        public IHost Build()
        {
            var host = inner.Build();

            Thread.Sleep(pause);

            return host;
        }

        public IHostBuilder ConfigureAppConfiguration(Action<HostBuilderContext, IConfigurationBuilder> configureDelegate)
            => Returning(inner.ConfigureAppConfiguration(configureDelegate));

        public IHostBuilder ConfigureContainer<TContainerBuilder>(Action<HostBuilderContext, TContainerBuilder> configureDelegate)
            => Returning(inner.ConfigureContainer(configureDelegate));

        public IHostBuilder ConfigureHostConfiguration(Action<IConfigurationBuilder> configureDelegate)
            => Returning(inner.ConfigureHostConfiguration(configureDelegate));

        public IHostBuilder ConfigureServices(Action<HostBuilderContext, IServiceCollection> configureDelegate)
            => Returning(inner.ConfigureServices(configureDelegate));

        public IHostBuilder UseServiceProviderFactory<TContainerBuilder>(IServiceProviderFactory<TContainerBuilder> factory)
            where TContainerBuilder : notnull
            => Returning(inner.UseServiceProviderFactory(factory));

        public IHostBuilder UseServiceProviderFactory<TContainerBuilder>(Func<HostBuilderContext, IServiceProviderFactory<TContainerBuilder>> factory)
            where TContainerBuilder : notnull
            => Returning(inner.UseServiceProviderFactory(factory));

        private LateHostBuilder Returning(IHostBuilder _) => this;
    }
}