using System.Net;
using System.Net.Http.Json;
using System.Text;

using AdoExport.Api.Services;
using AdoExport.Api.Telemetry;
using AdoExport.Auditing;
using AdoExport.Client.AdoApi;

using FluentResults;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// What must never be in telemetry, checked on the spans an exporter would receive from the
/// real application: the audit id, the organisation name, the user descriptors, the token
/// and the authorisation header, and the messages of exceptions.
/// </summary>
/// <remarks>
/// The tests that need an Azure DevOps call send it to a server on the loopback address, so
/// the HTTP client and its instrumentation are the real ones. Before the scrubber was
/// registered, the instrumentation recorded, tried on .NET 10 with version 1.22.0 of the
/// libraries: on the server span <c>url.path</c> with the audit id and <c>url.query</c> with
/// the names of the parameters and their values replaced by <c>Redacted</c>; on the client
/// span <c>url.full</c> with the whole path, organisation name and descriptor included, and
/// only the query values replaced.
/// </remarks>
public class TelemetryNeverRecordsTests
{
    private const string Organization = "contoso-secret-org";

    private const string Descriptor = "aad.SECRETDESCRIPTOR";

    private const string Token = "SECRET-PERSONAL-ACCESS-TOKEN";

    private static readonly Dictionary<string, string?> Console = new() { ["Telemetry:Exporter"] = "Console" };

    private static HttpRequestMessage Get(string url, string traceparent)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("traceparent", traceparent);

        return request;
    }

    // --- the audit id on the server side ---

    [TestCase("/api/audit/{0}", "api/Audit/{auditId:guid}")]
    [TestCase("/api/audit/{0}?auditId={0}", "api/Audit/{auditId:guid}")]
    [TestCase("/api/users?auditId={0}", "api/Users")]
    [TestCase("/api/pats?auditId={0}", "api/Pats")]
    [TestCase("/api/rules/pats?auditId={0}", null)]
    [TestCase("/api/reports?auditId={0}", "api/Reports")]
    [TestCase("/api/does-not-exist/{0}?auditId={0}", null)]
    public async Task AResultRequestLeavesTheAuditIdOutOfItsSpan(string pathTemplate, string? route)
    {
        await using var factory = new TelemetryApiFactory(Console);
        using var client = factory.CreateClient();
        var auditId = Guid.NewGuid();
        var (header, traceId) = TelemetryApiFactory.NewTrace();

        using var response = await client.SendAsync(Get(string.Format(pathTemplate, auditId), header));

        var spans = await factory.SpansOfAsync(traceId, TelemetryApiFactory.HasServerSpan);
        var span = spans.Should().ContainSingle(span => span.Kind == System.Diagnostics.ActivityKind.Server).Subject;
        span.Tags.Should().NotContainKey("url.path").And.NotContainKey("url.query").And.NotContainKey("url.full");
        if (route is not null)
        {
            span.Tags["http.route"].Should().Be(route);
        }

        spans.SelectMany(s => s.AllText())
            .Should()
            .NotContain(text => text.Contains(auditId.ToString(), StringComparison.OrdinalIgnoreCase)
                || text.Contains(auditId.ToString("N"), StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public async Task TheHealthCheckIsNotTraced()
    {
        await using var factory = new TelemetryApiFactory(Console);
        using var client = factory.CreateClient();
        var (header, traceId) = TelemetryApiFactory.NewTrace();

        using var health = await client.SendAsync(Get("/healthz", header));
        using var version = await client.SendAsync(Get("/api/version", header));

        health.StatusCode.Should().Be(HttpStatusCode.OK);
        (await factory.SpansOfAsync(traceId, TelemetryApiFactory.HasServerSpan))
            .Should()
            .ContainSingle("only the request that is not the health check leaves a span")
            .Which.Tags["http.route"].Should().Be("api/Version");
    }

    // --- an Azure DevOps call ---

    [Test]
    public async Task ACallToAzureDevOpsLeavesTheOrganizationTheDescriptorAndTheTokenOutOfItsSpan()
    {
        await using var fake = await FakeAzureDevOps.StartAsync(HttpStatusCode.OK);
        await using var factory = new TelemetryApiFactory(Console, TelemetryApiFactory.RoutedTo(fake));
        var http = factory.Services.GetRequiredService<IHttpClientFactory>().CreateClient(AdoApiClient.HttpClientName);
        var (_, traceId) = TelemetryApiFactory.NewTrace();

        var authorization = Convert.ToBase64String(Encoding.ASCII.GetBytes($":{Token}"));
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"https://vssps.dev.azure.com/{Organization}/_apis/graph/memberships/{Descriptor}?api-version=7.1-preview.1&direction=up");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Basic", authorization);

        using (var root = new System.Diagnostics.Activity("test").SetParentId($"00-{traceId}-0123456789abcdef-01").Start())
        {
            using var response = await http.SendAsync(request);
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }

        // The call was made as written: the organisation, the descriptor and the token did
        // travel. Without this, the assertions below could pass for a request that never had them.
        fake.Requests.Should().ContainSingle()
            .Which.Should().Match<FakeAzureDevOps.ReceivedRequest>(received =>
                received.PathAndQuery.Contains(Organization) && received.PathAndQuery.Contains(Descriptor)
                && received.Authorization == $"Basic {authorization}");

        var spans = await factory.SpansOfAsync(traceId, found => found.Any(span => span.Kind == System.Diagnostics.ActivityKind.Client));
        var client = spans.Should().ContainSingle(span => span.Kind == System.Diagnostics.ActivityKind.Client).Subject;
        client.Tags["ado.api.area"].Should().Be("graph");
        client.Tags["http.request.method"].Should().Be("GET");
        client.Tags["http.response.status_code"].Should().Be("200");
        client.Tags.Should().NotContainKey("url.full");

        spans.SelectMany(span => span.AllText())
            .Should()
            .NotContain(text => text.Contains(Organization) || text.Contains(Descriptor) || text.Contains(Token)
                || text.Contains(authorization) || text.Contains("api-version") || text.Contains("direction"));
    }

    // --- a whole audit ---

    [TestCase(true)]
    [TestCase(false)]
    public async Task AnAuditNamesTheOrganizationOnlyWhenTheUserAgreedAndNeverOnTheOtherSpans(bool agreed)
    {
        await using var fake = await FakeAzureDevOps.StartAsync(HttpStatusCode.NotFound);
        await using var factory = new TelemetryApiFactory(Console, TelemetryApiFactory.RoutedTo(fake));
        using var client = factory.CreateClient();
        var (header, traceId) = TelemetryApiFactory.NewTrace();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/audit")
        {
            Content = JsonContent.Create(new
            {
                organization = Organization,
                pat = Token,
                email = "someone.secret@example.com",
                acceptedDataPolicy = true,
                acceptedAnonymousAuditLogging = agreed,
            }),
        };
        request.Headers.Add("traceparent", header);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "the fake server answers every call with 404, which is an organization that does not exist");
        fake.Requests.Should().NotBeEmpty().And.OnlyContain(received => received.PathAndQuery.Contains(Organization));

        var spans = await factory.SpansOfAsync(traceId, found => found.Any(span => span.Tags.GetValueOrDefault("http.route") == "api/Audit") && found.Any(span => span.Source == AuditorTelemetry.Name));
        var server = spans.Should().ContainSingle(span => span.Source == "Microsoft.AspNetCore" && span.Tags.GetValueOrDefault("http.route") == "api/Audit").Subject;
        var audit = spans.Should().ContainSingle(span => span.Source == AuditorTelemetry.Name).Subject;

        audit.Name.Should().Be(AuditorTelemetry.AuditSpanName);
        audit.ParentSpanId.Should().Be(server.SpanId);
        audit.Tags["outcome"].Should().Be("organization_not_found");
        spans.Should().Contain(span => span.Kind == System.Diagnostics.ActivityKind.Client && span.Tags.GetValueOrDefault("ado.api.area") == "graph");

        if (agreed)
        {
            audit.Tags[AuditorTelemetry.OrganizationTag].Should().Be(Organization);
        }
        else
        {
            audit.Tags.Should().NotContainKey(AuditorTelemetry.OrganizationTag);
        }

        var everythingElse = spans.Where(span => span.Source != AuditorTelemetry.Name).SelectMany(span => span.AllText());
        everythingElse.Should().NotContain(text => text.Contains(Organization) || text.Contains(Token) || text.Contains("secret@example.com"));

        var all = spans.SelectMany(span => span.AllText());
        all.Should().NotContain(text => text.Contains(Token) || text.Contains("secret@example.com"));
        if (agreed == false)
        {
            all.Should().NotContain(text => text.Contains(Organization));
        }
    }

    // --- an exception ---

    [Test]
    public async Task AnUnhandledExceptionRecordsItsTypeOnTheSpanAndNeverItsMessage()
    {
        await using var factory = new TelemetryApiFactory(Console, services =>
        {
            services.RemoveAll<IAuditService>();
            services.AddScoped<IAuditService, ThrowingAuditService>();
        });
        using var client = factory.CreateClient();
        var (header, traceId) = TelemetryApiFactory.NewTrace();

        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/audit")
        {
            Content = JsonContent.Create(new
            {
                organization = Organization,
                pat = Token,
                email = "someone@example.com",
                acceptedDataPolicy = true,
                acceptedAnonymousAuditLogging = false,
            }),
        };
        request.Headers.Add("traceparent", header);

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);

        var spans = await factory.SpansOfAsync(traceId, TelemetryApiFactory.HasServerSpan);
        var server = spans.Should().ContainSingle(span => span.Source == "Microsoft.AspNetCore").Subject;
        server.Status.Should().Be(System.Diagnostics.ActivityStatusCode.Error);
        var recorded = server.Events.Should().ContainSingle().Subject;
        recorded.Name.Should().Be("exception");
        recorded.Tags.Should().BeEquivalentTo(new Dictionary<string, string?> { ["exception.type"] = typeof(InvalidOperationException).FullName });

        spans.SelectMany(span => span.AllText())
            .Should()
            .NotContain(text => text.Contains(ThrowingAuditService.Message) || text.Contains(Organization) || text.Contains("StackTrace"));
    }

    private sealed class ThrowingAuditService : IAuditService
    {
        public const string Message = "the user aad.SECRETDESCRIPTOR of contoso-secret-org could not be read";

        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
            => throw new InvalidOperationException(Message);
    }
}