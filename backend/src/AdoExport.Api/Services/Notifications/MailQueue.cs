using System.Threading.Channels;

using AdoExport.Api.Telemetry;

using FluentResults;

namespace AdoExport.Api.Services.Notifications;

/// <summary>
/// A bounded queue in memory and the background service that works it off.
/// </summary>
/// <remarks>
/// Audit metrics and error reports are for the operators. The user's request must not get
/// slower or fail because one of them could not be sent, so the request only puts the send
/// into this queue, and a single worker runs the sends one after another. A failure ends up
/// in the log and in a counter, never in the request.
/// <para>
/// When the queue is full, the new mail is dropped. A mail service that stays unreachable
/// would otherwise let the queue grow with every audit until the process runs out of memory.
/// </para>
/// <para>
/// On shutdown the queue stops accepting and sends what it holds. The host stops its web
/// server first and this service afterwards, so the requests still running at that point
/// have queued their mails by then. The host gives the stop as long as
/// <c>HostOptions.ShutdownTimeout</c>, 30 seconds unless set otherwise; this service does
/// not change it. When that time is up the remaining mails are given up and the number is
/// logged. They are in memory only, so a stop by force or a crash loses them as before.
/// </para>
/// </remarks>
public sealed class MailQueue : IHostedService, IMailQueue
{
    /// <summary>
    /// How many mails wait at most. An audit queues one mail, so this is far more than
    /// the rate limit lets a mail service fall behind by.
    /// </summary>
    public const int DefaultCapacity = 100;

    private readonly Channel<QueuedMail> _queue;

    private readonly ILogger<MailQueue> _logger;

    private readonly AuditorTelemetry _telemetry;

    private Task? _worker;

    private volatile bool _accepting = true;

    private volatile bool _givenUp;

    public MailQueue(ILogger<MailQueue> logger, AuditorTelemetry telemetry)
        : this(logger, telemetry, DefaultCapacity)
    {
    }

    internal MailQueue(ILogger<MailQueue> logger, AuditorTelemetry telemetry, int capacity)
    {
        Guard.IsNotNull(logger);
        Guard.IsNotNull(telemetry);
        Guard.IsGreaterThan(capacity, 0);

        _logger = logger;
        _telemetry = telemetry;

        // Wait, not DropWrite: TryWrite only reports a full queue with Wait. DropWrite
        // would answer true and lose the mail without anyone being told.
        _queue = Channel.CreateBounded<QueuedMail>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    /// <inheritdoc />
    public bool TryEnqueue(MailKind kind, Func<Task<Result>> send)
    {
        Guard.IsNotNull(send);

        if (_queue.Writer.TryWrite(new QueuedMail(kind, send)))
        {
            return true;
        }

        var reason = _accepting ? "queue_full" : "shutting_down";

        _telemetry.RecordMailDropped(kind, reason);
        _logger.LogWarning(
            "The {Description} mail was dropped: {Reason}",
            kind.Describe(),
            _accepting ? "the mail queue is full" : "the service is shutting down");

        return false;
    }

    /// <summary>
    /// Starts the worker. It is not a <c>BackgroundService</c> on purpose: that class cancels
    /// its token when it is stopped, and whether the worker had begun by then must not decide
    /// if the queued mails are sent.
    /// </summary>
    public Task StartAsync(CancellationToken cancellationToken)
    {
        _worker ??= Task.Run(WorkAsync, CancellationToken.None);

        return Task.CompletedTask;
    }

    /// <summary>
    /// Stops accepting mails, sends what is queued and returns when that is done or when
    /// <paramref name="cancellationToken" /> is, whichever comes first.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _accepting = false;
        _queue.Writer.TryComplete();

        if (_worker is null)
        {
            return;
        }

        await _worker.WaitAsync(cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

        if (_worker.IsCompleted == false)
        {
            // What the time being up does to the worker: it stops after the send it is in.
            _givenUp = true;

            _logger.LogWarning(
                "The service stopped before the mail queue was empty: {Count} mails were given up, and a send may still have been running",
                _queue.Reader.Count);
        }
    }

    private async Task WorkAsync()
    {
        // The loop ends when the queue was closed and is empty.
        await foreach (var mail in _queue.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            if (_givenUp)
            {
                return;
            }

            await SendAsync(mail).ConfigureAwait(false);
        }
    }

    private async Task SendAsync(QueuedMail mail)
    {
        var description = mail.Kind.Describe();

        try
        {
            var result = await mail.Send().ConfigureAwait(false);

            if (result is { IsFailed: true })
            {
                _logger.LogError("The {Description} mail was not sent: {Result}", description, result);
                _telemetry.RecordMailSend(mail.Kind, sent: false);

                return;
            }

            _telemetry.RecordMailSend(mail.Kind, sent: true);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "The {Description} mail was not sent", description);
            _telemetry.RecordMailSend(mail.Kind, sent: false);
        }
    }

    private readonly record struct QueuedMail(MailKind Kind, Func<Task<Result>> Send);
}