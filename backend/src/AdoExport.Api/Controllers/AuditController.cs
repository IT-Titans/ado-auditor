using System.Globalization;

using AdoExport.Api.Configuration;
using AdoExport.Api.Controllers.Extensions;
using AdoExport.Api.Controllers.Models;
using AdoExport.Api.Controllers.Transformers;
using AdoExport.Api.RateLimiting;
using AdoExport.Api.Repositories;
using AdoExport.Api.Services;
using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Services.UserConsent;
using AdoExport.Api.Telemetry;
using AdoExport.Client.AdoApi.Errors;
using AdoExport.Common.Errors;
using AdoExport.Common.Services;

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AdoExport.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuditController : ControllerBase
{
    /// <summary>
    /// The wait offered to a caller when Azure DevOps throttled the audit without saying for how long.
    /// </summary>
    private static readonly TimeSpan DefaultRetryAfter = TimeSpan.FromMinutes(1);

    private readonly ILogger<AuditController> _logger;

    private readonly IOptions<AuditLogsMailConfiguration> _auditLogsMailOptions;

    private readonly ISendMailService _sendMailService;

    private readonly IMailQueue _mailQueue;

    private readonly AuditorTelemetry _telemetry;

    public AuditController(
        ILogger<AuditController> logger,
        IOptions<AuditLogsMailConfiguration> auditLogsMailOptions,
        ISendMailService sendMailService,
        IMailQueue mailQueue,
        AuditorTelemetry telemetry)
    {
        Guard.IsNotNull(logger);
        Guard.IsNotNull(auditLogsMailOptions);
        Guard.IsNotNull(sendMailService);
        Guard.IsNotNull(mailQueue);
        Guard.IsNotNull(telemetry);

        _logger = logger;
        _auditLogsMailOptions = auditLogsMailOptions;
        _sendMailService = sendMailService;
        _mailQueue = mailQueue;
        _telemetry = telemetry;
    }

    [EnableRateLimiting(RateLimitPolicies.Audit)]
    [HttpPost(Name = "StartAudit")]
    [ProducesResponseType(typeof(Guid), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(string), StatusCodes.Status500InternalServerError)]
    [ProducesResponseType(typeof(string), StatusCodes.Status502BadGateway)]
    [ProducesResponseType(typeof(string), StatusCodes.Status503ServiceUnavailable)]
    [ProducesResponseType(typeof(string), StatusCodes.Status504GatewayTimeout)]
    public async Task<IActionResult> StartAudit(
        [FromBody] StartAuditModel model,
        CancellationToken cancellationToken,
        [FromServices] IAuditService auditService,
        [FromServices] ScopedAuditKeyBearer auditKeyBearer,
        [FromServices] ScopedUserCredentialsBearer userCredentialsBearer,
        [FromServices] IUserConsentService userConsentService,
        [FromServices] IDateTimeService dateTimeService)
    {
        if (model.AcceptedDataPolicy.GetValueOrDefault() != true)
        {
            return BadRequest("Consent for privacy policy is required");
        }

        var auditId = Guid.NewGuid();

        var storeUserConsentResult = await userConsentService
            .StoreUserConsentForAuditAsync(
                auditId.ToString(),
                model.Email,
                model.AcceptedAnonymousAuditLogging.GetValueOrDefault(),
                dateTimeService.UtcNow())
            .ConfigureAwait(false);
        if (storeUserConsentResult.IsFailed)
        {
            // do not do anything when storing consent failed
            return StatusCode(StatusCodes.Status500InternalServerError);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var auditKey = auditId.ToString();

        return await auditKeyBearer.ScopedAsync<IActionResult>(auditKey, async () =>
        {
            var metrics = new AuditMetrics()
            {
                AuditId = auditId.ToString(),
            };

            var loggingAccepted = model.AcceptedAnonymousAuditLogging.GetValueOrDefault();
            if (loggingAccepted)
            {
                // only add the organization name if the user gave explicit consent to anonymous logging
                metrics.Add("organizationName", model.Organization);
            }

            // The same consent decides whether the span of the audit carries the organization
            // name. The counters never do.
            using var run = _telemetry.StartAudit(loggingAccepted ? model.Organization : null);

            try
            {
                var auditResult = await userCredentialsBearer.ScopedAsync(model.Organization, model.Pat, () => auditService.CreateAuditAsync(auditId, cancellationToken)).ConfigureAwait(false);
                if (auditResult.IsFailed)
                {
                    if (auditResult.RequestWasCanceled())
                    {
                        run.Outcome = AuditOutcome.Cancelled;
                        metrics.Add("failed", "user canceled audit");
                        throw new OperationCanceledException(cancellationToken);
                    }

                    if (auditResult.HasError<OrganizationNotFoundError>())
                    {
                        run.Outcome = AuditOutcome.OrganizationNotFound;
                        metrics.Add("failed", "organization not found");
                        return Unauthorized("Organization not found");
                    }

                    if (auditResult.HasError<InsufficientRightsError>())
                    {
                        run.Outcome = AuditOutcome.MissingPermissions;
                        metrics.Add("failed", "invalid pat scopes / user lacks permissions");
                        return Unauthorized("PAT scopes are invalid or user lacks permissions");
                    }

                    if (auditResult.HasError<InvalidPatError>())
                    {
                        run.Outcome = AuditOutcome.TokenRejected;
                        metrics.Add("failed", "invalid pat");
                        return Unauthorized("PAT is invalid");
                    }

                    if (auditResult.HasError<AdoThrottledError>(out var throttledErrors))
                    {
                        run.Outcome = AuditOutcome.Throttled;
                        metrics.Add("failed", "azure devops throttled the audit");

                        // Tell the caller when to come back; without a hint from Azure DevOps, wait out a minute.
                        var retryAfter = throttledErrors.First().RetryAfter ?? DefaultRetryAfter;
                        Response.Headers.RetryAfter = Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
                        return StatusCode(StatusCodes.Status503ServiceUnavailable, "Azure DevOps is limiting the requests, try again later");
                    }

                    if (auditResult.HasError<AdoRequestTimedOutError>())
                    {
                        run.Outcome = AuditOutcome.TimedOut;
                        metrics.Add("failed", "azure devops timed out");
                        return StatusCode(StatusCodes.Status504GatewayTimeout, "Azure DevOps did not answer in time");
                    }

                    if (auditResult.HasError<IncompleteAnswerError>(out var incompleteErrors))
                    {
                        // The error names the entry and the member, never a value from the organization.
                        var incompleteAnswer = incompleteErrors.First();
                        run.Outcome = AuditOutcome.IncompleteAnswer;
                        metrics.Add("failed", incompleteAnswer.Message);
                        _logger.LogWarning("Azure DevOps answered with incomplete data: {Entry}.{Member}", incompleteAnswer.Entry, incompleteAnswer.Member);
                        return StatusCode(StatusCodes.Status502BadGateway, incompleteAnswer.Message);
                    }

                    run.Outcome = AuditOutcome.Failed;
                    metrics.Add("failed", auditResult.ToString());
                    _logger.LogError("Error occurred during audit creation: {result}", auditResult);

                    return StatusCode(StatusCodes.Status500InternalServerError);
                }

                var audit = auditResult.Value;

                metrics
                    .Add("requestedAt", audit.Metadata.RequestedAuditAt.ToString(CultureInfo.InvariantCulture))
                    .Add("createdAt", audit.Metadata.CreatedAuditAt.ToString(CultureInfo.InvariantCulture))
                    .Add("apisInUseFor", (audit.Metadata.FinishRequestAuditDataAt - audit.Metadata.StartRequestAuditDataAt).ToString());

                run.Outcome = AuditOutcome.Succeeded;

                return Ok(auditId);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                run.Outcome = AuditOutcome.Cancelled;
                throw;
            }
            finally
            {
                QueueAuditMetricsMail(metrics);
            }
        }).ConfigureAwait(false);
    }

    private void QueueAuditMetricsMail(AuditMetrics metrics)
    {
        var options = _auditLogsMailOptions.Value;
        if (options.Enabled == false)
        {
            return;
        }

        // Not awaited: the metrics are for us, and the user must neither wait for them nor
        // see an error because of them. A failure ends up in the log. A mail the queue has no
        // room for is dropped, which the queue logs and counts.
        _mailQueue.TryEnqueue(
            MailKind.AuditMetrics,
            () => _sendMailService.SendAuditMetricsMailAsync(options.Sender, options.Receiver, metrics));
    }

    [HttpGet("{auditId:guid}", Name = "GetAuditSummaries")]
    [ProducesResponseType(typeof(AuditResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(string), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(string), StatusCodes.Status410Gone)]
    public async Task<IActionResult> GetAuditSummary(
        Guid auditId,
        [FromServices] AuditControllerTransformer transformer,
        [FromServices] ScopedAuditKeyBearer auditKeyBearer,
        [FromServices] IAuditRepository auditRepository)
    {
        if (auditId == Guid.Empty)
        {
            return BadRequest("Audit-Id is required");
        }

        var auditKey = auditId.ToString();
        return await auditKeyBearer.ScopedAsync<IActionResult>(auditKey, async () =>
        {
            var auditResult = await auditRepository.GetAuditByIdAsync(auditId).ConfigureAwait(false);
            if (auditResult.IsFailed)
            {
                return this.AuditExpiredStatusCode();
            }

            return Ok(transformer.TransformAuditToAuditResultDto(auditResult.Value));
        }).ConfigureAwait(false);
    }
}