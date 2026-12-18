using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Json;

using AdoExport.Api.Services;
using AdoExport.Api.Tests.Controllers.Support;
using AdoExport.Auditing;
using AdoExport.Common.Errors;

using FluentResults;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using OpenTelemetry.Metrics;

namespace AdoExport.Api.Tests.Telemetry;

/// <summary>
/// The metrics of the audit endpoint, from the request to what an exporter is handed.
/// </summary>
public class AuditMetricsTests
{
    private static object Request(string organization, bool agreed = false) => new
    {
        organization,
        pat = "a-personal-access-token",
        email = "someone@example.com",
        acceptedDataPolicy = true,
        acceptedAnonymousAuditLogging = agreed,
    };

    [Test]
    public async Task EveryAnswerOfTheAuditEndpointIsCountedUnderItsOutcome()
    {
        // One host and one request after the other, so that each request is the only one
        // that can have added to the counter.
        await using var factory = new ControllerApiFactory();
        _ = factory.Services;
        using var metrics = new MetricRecorder(factory.Services.GetRequiredService<IMeterFactory>());
        using var client = factory.CreateUniqueClient();

        var cases = new (string Organization, HttpStatusCode Status, string Outcome)[]
        {
            (ControllerApiFactory.OrganizationOk, HttpStatusCode.OK, "succeeded"),
            (ControllerApiFactory.OrganizationNotFound, HttpStatusCode.Unauthorized, "organization_not_found"),
            (ControllerApiFactory.OrganizationInsufficientRights, HttpStatusCode.Unauthorized, "missing_permissions"),
            (ControllerApiFactory.OrganizationInvalidPat, HttpStatusCode.Unauthorized, "token_rejected"),
            (ControllerApiFactory.OrganizationThrottled, HttpStatusCode.ServiceUnavailable, "throttled"),
            (ControllerApiFactory.OrganizationTimedOut, HttpStatusCode.GatewayTimeout, "timed_out"),
            (ControllerApiFactory.OrganizationIncompleteAnswer, HttpStatusCode.BadGateway, "incomplete_answer"),
            (ControllerApiFactory.OrganizationUnexpectedFailure, HttpStatusCode.InternalServerError, "failed"),
        };

        var expected = new List<string>();
        foreach (var (organization, status, outcome) in cases)
        {
            using var response = await client.PostAsJsonAsync("/api/audit", Request(organization, agreed: true));

            response.StatusCode.Should().Be(status);
            expected.Add(outcome);

            metrics.Of("ado_auditor.audits").Select(m => m.Tags["outcome"]).Should().Equal(expected);
            metrics.Of("ado_auditor.audit.duration").Select(m => m.Tags["outcome"]).Should().Equal(expected);
        }

        metrics.Of("ado_auditor.audits")
            .Concat(metrics.Of("ado_auditor.audit.duration"))
            .SelectMany(m => m.Tags.Keys)
            .Should()
            .OnlyContain(key => key == "outcome", "the organization name would be a dimension without an end");
    }

    [Test]
    public async Task ACanceledAuditIsCountedAsCanceled()
    {
        // The stand-in answers as the audit service does when the caller went away. The
        // token of this request is not canceled, so the controller's exception ends in the
        // exception middleware here; what is looked at is only the counter.
        await using var factory = new TelemetryApiFactory(configureServices: services =>
        {
            services.RemoveAll<IAuditService>();
            services.AddScoped<IAuditService, CanceledAuditService>();
        });
        using var metrics = new MetricRecorder(factory.Services.GetRequiredService<IMeterFactory>());
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", Request("contoso"));

        metrics.Of("ado_auditor.audits").Should().ContainSingle().Which.Tags["outcome"].Should().Be("cancelled");
    }

    [Test]
    public async Task AnExceptionInsideTheAuditIsCountedAsFailedAndAsUnhandled()
    {
        await using var factory = new TelemetryApiFactory(configureServices: services =>
        {
            services.RemoveAll<IAuditService>();
            services.AddScoped<IAuditService, ThrowingAuditService>();
        });
        using var metrics = new MetricRecorder(factory.Services.GetRequiredService<IMeterFactory>());
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", Request("contoso"));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        metrics.Of("ado_auditor.audits").Should().ContainSingle().Which.Tags["outcome"].Should().Be("failed");
        metrics.Of("ado_auditor.unhandled_exceptions")
            .Should()
            .ContainSingle()
            .Which.Tags["exception.type"].Should().Be("System.InvalidOperationException");
    }

    [Test]
    public async Task TheExporterIsHandedTheAuditMetricsWithTheOutcomeAsTheOnlyDimension()
    {
        const string organization = "contoso-secret-org";

        await using var fake = await FakeAzureDevOps.StartAsync(HttpStatusCode.NotFound);
        await using var factory = new TelemetryApiFactory(
            new Dictionary<string, string?> { ["Telemetry:Exporter"] = "Console" },
            TelemetryApiFactory.RoutedTo(fake));
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", Request(organization, agreed: true));
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        factory.Services.GetRequiredService<MeterProvider>().ForceFlush(10_000).Should().BeTrue();

        // Meters of tests that run at the same time reach this provider as well, so what is
        // looked for is a point of this audit, not the only one.
        var audits = factory.Metrics.Where(metric => metric.Name == "ado_auditor.audits").ToList();
        audits.Should().Contain(metric => metric.Tags.Count == 1 && metric.Tags["outcome"] == "organization_not_found");
        audits.Should().OnlyContain(metric => metric.Tags.Keys.All(key => key == "outcome"));

        var durations = factory.Metrics.Where(metric => metric.Name == "ado_auditor.audit.duration").ToList();
        durations.Should().Contain(metric => metric.Tags["outcome"] == "organization_not_found");
        durations.Should().Contain(
            metric => metric.Tags["outcome"] == "organization_not_found" && metric.BucketBounds.Contains(60) && metric.BucketBounds.Contains(0.5),
            "the buckets are the ones for seconds, not the defaults of the SDK");

        factory.Metrics.Select(metric => metric.Name).Should().Contain("http.server.request.duration").And.Contain("http.client.request.duration");

        factory.Metrics
            .SelectMany(metric => metric.Tags.Values)
            .Should()
            .NotContain(value => value != null && (value.Contains(organization) || value.Contains("a-personal-access-token") || value.Contains("someone@example.com")));
    }

    private sealed class CanceledAuditService : IAuditService
    {
        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
            => Task.FromResult(Result.Fail<Audit>(new RequestWasCanceledError()));
    }

    private sealed class ThrowingAuditService : IAuditService
    {
        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
            => throw new InvalidOperationException("boom");
    }
}