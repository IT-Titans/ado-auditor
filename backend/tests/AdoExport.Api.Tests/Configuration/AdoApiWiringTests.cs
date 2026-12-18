using System.Net;
using System.Text;

using AdoExport.Api.Services;
using AdoExport.Api.Tests.Hosting;
using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Models;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;

namespace AdoExport.Api.Tests.Configuration;

/// <summary>
/// Checks, against the real service registrations, that the settings reach the Azure DevOps client and that its
/// requests go through the retry handler.
/// </summary>
public class AdoApiWiringTests
{
    [Test]
    public async Task The_settings_are_bound_from_the_AdoApi_section()
    {
        await using var factory = new WiringFactory(
            new Dictionary<string, string?>
            {
                ["AdoApi:MaxDegreeOfParallelism"] = "2",
                ["AdoApi:MaxRetries"] = "5",
                ["AdoApi:RetryBaseDelay"] = "00:00:00.5",
            },
            _ => new HttpResponseMessage(HttpStatusCode.OK));

        var options = factory.Services.GetRequiredService<IOptions<AdoApiConfiguration>>().Value;

        options.MaxDegreeOfParallelism.Should().Be(2);
        options.MaxRetries.Should().Be(5);
        options.RetryBaseDelay.Should().Be(TimeSpan.FromMilliseconds(500));
        options.MaxRetryDelay.Should().Be(new AdoApiConfiguration().MaxRetryDelay, "unset values keep their defaults");
    }

    [Test]
    public void An_invalid_setting_keeps_the_application_from_starting()
    {
        using var factory = new WiringFactory(
            new Dictionary<string, string?> { ["AdoApi:MaxDegreeOfParallelism"] = "0" },
            _ => new HttpResponseMessage(HttpStatusCode.OK));

        FluentActions.Invoking(() => factory.Services).Should().Throw<OptionsValidationException>();
    }

    [Test]
    public async Task A_throttled_request_to_Azure_DevOps_is_retried_by_the_registered_client()
    {
        var calls = 0;
        await using var factory = new WiringFactory(
            new Dictionary<string, string?> { ["AdoApi:RetryBaseDelay"] = "00:00:00.001" },
            _ => Interlocked.Increment(ref calls) == 1
                ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("""{"count":0,"value":[]}""", Encoding.UTF8, "application/json"),
                });

        var users = await factory.GetAllUsersAsync();

        users.Should().BeEmpty();
        calls.Should().Be(2);
    }

    [Test]
    public async Task Other_http_clients_are_not_retried()
    {
        // Only the requests to Azure DevOps are retried; the default client has to stay as it was.
        await using var factory = new WiringFactory(
            new Dictionary<string, string?>(),
            _ => new HttpResponseMessage(HttpStatusCode.OK));

        var handlerBuilders = factory.Services.GetRequiredService<IOptionsMonitor<HttpClientFactoryOptions>>();

        handlerBuilders.Get(AdoApiClient.HttpClientName).HttpMessageHandlerBuilderActions.Should().NotBeEmpty();
        handlerBuilders.Get(Options.DefaultName).HttpMessageHandlerBuilderActions
            .Should().BeEmpty("the plain client has no retry handler");
    }

    private sealed class WiringFactory(
        Dictionary<string, string?> settings,
        Func<HttpRequestMessage, HttpResponseMessage> azureDevOps) : WebApplicationFactory<Program>
    {
        private readonly StartGate _gate = new();

        public async Task<UserDto[]> GetAllUsersAsync()
        {
            using var scope = Services.CreateScope();
            var provider = scope.ServiceProvider;

            // The credentials are only readable inside these two scopes, exactly as during an audit.
            return await provider.GetRequiredService<ScopedAuditKeyBearer>().ScopedAsync("wiring-audit", () =>
                provider.GetRequiredService<ScopedUserCredentialsBearer>().ScopedAsync("contoso", "a-pat", () =>
                    provider.GetRequiredService<IAdoApiClient>().GetAllUsersAsync(CancellationToken.None)));
        }

        // One test expects the start to fail, and the gate makes it see why.
        protected override IHost CreateHost(IHostBuilder builder) => _gate.Start(builder);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");

            builder.ConfigureTestServices(_gate.Register);

            builder.ConfigureAppConfiguration((_, configuration) =>
            {
                var all = new Dictionary<string, string?>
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
                    ["Caches:CacheExpiry"] = "00:30:00",
                };

                foreach (var (key, value) in settings)
                {
                    all[key] = value;
                }

                configuration.AddInMemoryCollection(all);
            });

            builder.ConfigureServices(services =>
            {
                services
                    .AddHttpClient(AdoApiClient.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new AnsweringHandler(azureDevOps));
            });
        }
    }

    private sealed class AnsweringHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(answer(request));
    }
}