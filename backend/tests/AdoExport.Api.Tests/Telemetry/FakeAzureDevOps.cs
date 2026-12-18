using System.Collections.Concurrent;
using System.Net;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// A server on the loopback address that answers in place of Azure DevOps, so that a call
/// goes through the real HTTP client and its instrumentation and still stays on the machine.
/// </summary>
internal sealed class FakeAzureDevOps : IAsyncDisposable
{
    private readonly WebApplication _app;

    private FakeAzureDevOps(WebApplication app, ConcurrentQueue<ReceivedRequest> requests)
    {
        _app = app;
        Requests = requests;
        Address = new Uri(app.Urls.First());
    }

    public Uri Address { get; }

    public ConcurrentQueue<ReceivedRequest> Requests { get; }

    public static async Task<FakeAzureDevOps> StartAsync(HttpStatusCode status, string body = """{"count":0,"value":[]}""")
    {
        var requests = new ConcurrentQueue<ReceivedRequest>();

        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();

        var app = builder.Build();
        app.Run(async context =>
        {
            requests.Enqueue(new ReceivedRequest(
                context.Request.Path + context.Request.QueryString,
                context.Request.Headers.Authorization.ToString()));

            context.Response.StatusCode = (int)status;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsync(body);
        });

        await app.StartAsync();

        return new FakeAzureDevOps(app, requests);
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    internal sealed record ReceivedRequest(string PathAndQuery, string Authorization);

    /// <summary>
    /// Sends every request to the fake server instead of the address it names, keeping path,
    /// query and headers. It stands right in front of the transport, so what the
    /// instrumentation of the HTTP client records is what it records for the real address
    /// but for the host.
    /// </summary>
    internal sealed class RedirectHandler(Uri target) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri = new UriBuilder(request.RequestUri!)
            {
                Scheme = target.Scheme,
                Host = target.Host,
                Port = target.Port,
            }.Uri;

            return base.SendAsync(request, cancellationToken);
        }
    }
}