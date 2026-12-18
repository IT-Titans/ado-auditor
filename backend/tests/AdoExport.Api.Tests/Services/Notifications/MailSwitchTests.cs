using System.Net;
using System.Net.Http.Json;

using AdoExport.Api.Services;
using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Tests.Controllers.Support;
using AdoExport.Api.Tests.Telemetry;
using AdoExport.Auditing;

using FluentResults;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AdoExport.Api.Tests.Services.Notifications;

/// <summary>
/// The audit metrics mail and the error report mail can be switched off. By default they
/// are sent, as before. The consent mail is not part of the switches.
/// </summary>
public class MailSwitchTests
{
    private static object AuditRequest(string email = "someone@example.com") => new
    {
        organization = "contoso",
        pat = "a-personal-access-token",
        email,
        acceptedDataPolicy = true,
        acceptedAnonymousAuditLogging = false,
    };

    private static void ReplaceAuditService<TService>(IServiceCollection services)
        where TService : class, IAuditService
    {
        services.RemoveAll<IAuditService>();
        services.AddScoped<IAuditService, TService>();
    }

    [Test]
    public async Task ByDefaultTheConsentMailAndTheMetricsMailAreSent()
    {
        await using var factory = new TelemetryApiFactory(configureServices: ReplaceAuditService<SucceedingAuditService>);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest());
        await factory.FlushMailQueueAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Mail.Mails.Select(mail => mail.Subject).Should().Contain(subject => subject.Contains("User Consent"))
            .And.Contain(subject => subject.Contains("Audit metrics"));
    }

    [Test]
    public async Task ByDefaultAnUnhandledExceptionSendsTheErrorReport()
    {
        await using var factory = new TelemetryApiFactory(configureServices: ReplaceAuditService<ThrowingAuditService>);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest());
        await factory.FlushMailQueueAsync();

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        factory.Mail.Mails
            .Should()
            .ContainSingle(mail => mail.Subject.Contains("Error reports"))
            .Which.Body.Should().Contain("boom").And.Contain("StackTrace");
    }

    [Test]
    public async Task SwitchingTheMetricsMailOffSendsNoMetricsMailAndNeedsNoAddress()
    {
        await using var factory = new TelemetryApiFactory(
            new Dictionary<string, string?>
            {
                ["AuditLogs:Enabled"] = "false",
                ["AuditLogs:Sender"] = null,
                ["AuditLogs:Receiver"] = "",
            },
            ReplaceAuditService<SucceedingAuditService>);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest());
        await factory.FlushMailQueueAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Mail.Mails.Select(mail => mail.Subject).Should().Contain(subject => subject.Contains("User Consent"))
            .And.NotContain(subject => subject.Contains("Audit metrics"));
    }

    [Test]
    public async Task SwitchingTheErrorReportOffSendsNoReportAndNeedsNoAddressButStillAnswersAndCounts()
    {
        await using var factory = new TelemetryApiFactory(
            new Dictionary<string, string?>
            {
                ["ErrorReports:Enabled"] = "false",
                ["ErrorReports:Sender"] = null,
                ["ErrorReports:Receiver"] = "",
            },
            ReplaceAuditService<ThrowingAuditService>);
        using var metrics = new MetricRecorder(factory.Services.GetRequiredService<System.Diagnostics.Metrics.IMeterFactory>());
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest());
        await factory.FlushMailQueueAsync();

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Internal Server Error");
        factory.Mail.Mails.Select(mail => mail.Subject).Should().NotContain(subject => subject.Contains("Error reports"));
        metrics.Of("ado_auditor.unhandled_exceptions").Should().ContainSingle();
    }

    [Test]
    public async Task TheConsentMailStaysMandatoryWhateverIsSwitchedOff()
    {
        var audits = new CountingAuditService();
        await using var factory = new TelemetryApiFactory(
            new Dictionary<string, string?> { ["AuditLogs:Enabled"] = "false", ["ErrorReports:Enabled"] = "false" },
            services =>
            {
                services.RemoveAll<IAuditService>();
                services.AddSingleton<IAuditService>(audits);
            });
        using var client = factory.CreateClient();

        // The mail of this address cannot be sent, which is how the record of consent fails.
        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest($"{ControllerApiFactory.TextMailFails}@example.com"));

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        audits.Started.Should().Be(0, "the token must not be used without proof of consent");
    }

    [Test]
    public async Task AFullQueueNeitherSlowsNorFailsTheAudit()
    {
        await using var factory = new TelemetryApiFactory(configureServices: services =>
        {
            ReplaceAuditService<SucceedingAuditService>(services);
            services.RemoveAll<IMailQueue>();
            services.AddSingleton<IMailQueue, FullQueue>();
        });
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/audit", AuditRequest());

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        factory.Mail.Mails.Select(mail => mail.Subject).Should().NotContain(subject => subject.Contains("Audit metrics"));
    }

    private sealed class SucceedingAuditService : IAuditService
    {
        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
            => Task.FromResult(Result.Ok(TestAuditData.Create(auditId).Audit));
    }

    private sealed class ThrowingAuditService : IAuditService
    {
        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
            => throw new InvalidOperationException("boom");
    }

    private sealed class CountingAuditService : IAuditService
    {
        private int _started;

        public int Started => Volatile.Read(ref _started);

        public Task<Result<Audit>> CreateAuditAsync(Guid auditId, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _started);

            return Task.FromResult(Result.Ok(TestAuditData.Create(auditId).Audit));
        }
    }

    private sealed class FullQueue : IMailQueue
    {
        public bool TryEnqueue(MailKind kind, Func<Task<Result>> send) => false;
    }
}