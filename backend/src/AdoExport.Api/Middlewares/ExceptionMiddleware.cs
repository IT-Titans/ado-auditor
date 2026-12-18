using System.Net;

using AdoExport.Api.Configuration;
using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Telemetry;

using Microsoft.Extensions.Options;

namespace AdoExport.Api.Middlewares;

public sealed class ExceptionMiddleware
{
    private readonly RequestDelegate _next;

    private readonly ILogger<ExceptionMiddleware> _logger;

    private readonly IMailQueue _mailQueue;

    private readonly AuditorTelemetry _telemetry;

    public ExceptionMiddleware(
        RequestDelegate next,
        ILogger<ExceptionMiddleware> logger,
        IMailQueue mailQueue,
        AuditorTelemetry telemetry)
    {
        Guard.IsNotNull(next);
        Guard.IsNotNull(logger);
        Guard.IsNotNull(mailQueue);
        Guard.IsNotNull(telemetry);

        _next = next;
        _logger = logger;
        _mailQueue = mailQueue;
        _telemetry = telemetry;
    }

    public async Task InvokeAsync(HttpContext httpContext)
    {
        try
        {
            await _next(httpContext).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (httpContext.RequestAborted.IsCancellationRequested)
        {
            // do nothing when request was canceled
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[{TraceId}] Got an unhandled error", httpContext.TraceIdentifier);

            // First, so that it is counted even when writing the answer fails as well.
            _telemetry.RecordUnhandledException(ex);

            await HandleExceptionAsync(httpContext, ex).ConfigureAwait(false);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;

        await context.Response.WriteAsync(new ErrorDetails()
        {
            TraceId = context.TraceIdentifier,
            StatusCode = context.Response.StatusCode,
            Message = "Internal Server Error"
        }.ToString()).ConfigureAwait(false);

        var sendMailOptions = context.RequestServices.GetRequiredService<IOptions<ErrorReportsMailConfiguration>>().Value;
        if (sendMailOptions.Enabled == false)
        {
            return;
        }

        var sendMailService = context.RequestServices.GetRequiredService<ISendMailService>();
        var report = new ErrorReport()
        {
            TraceId = context.TraceIdentifier,
            Message = exception.Message,
            StackTrace = exception.StackTrace,
        };

        // Not awaited. No need to block execution for this. A report that cannot be sent is
        // logged, so the error it was about is not lost twice.
        _mailQueue.TryEnqueue(
            MailKind.ErrorReport,
            () => sendMailService.SendErrorReportMailAsync(sendMailOptions.Sender, sendMailOptions.Receiver, report));
    }
}