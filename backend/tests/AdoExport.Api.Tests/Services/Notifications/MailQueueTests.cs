using System.Diagnostics.Metrics;

using AdoExport.Api.Services.Notifications;
using AdoExport.Api.Telemetry;
using AdoExport.Api.Tests.Repositories;
using AdoExport.Api.Tests.Telemetry;

using FluentResults;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AdoExport.Api.Tests.Services.Notifications;

/// <summary>
/// A mail nobody waits for may fail, but not without a trace and never into the request
/// that queued it. The queue is bounded, and it empties itself when the host stops.
/// </summary>
[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
public class MailQueueTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly CapturingLogger<MailQueue> _logger = new();

    private readonly ServiceProvider _services;

    private readonly AuditorTelemetry _telemetry;

    private readonly MetricRecorder _metrics;

    public MailQueueTests()
    {
        _services = new ServiceCollection().AddMetrics().BuildServiceProvider();

        var meters = _services.GetRequiredService<IMeterFactory>();
        _telemetry = new AuditorTelemetry(meters);
        _metrics = new MetricRecorder(meters);
    }

    [TearDown]
    public void Dispose()
    {
        _metrics.Dispose();
        _services.Dispose();
    }

    private MailQueue CreateQueue(int capacity = MailQueue.DefaultCapacity) => new(_logger, _telemetry, capacity);

    private static Func<Task<Result>> Sends(Action? onSend = null) => () =>
    {
        onSend?.Invoke();

        return Task.FromResult(Result.Ok());
    };

    // --- delivery ---

    [Test]
    public async Task SendsTheQueuedMailsOneAfterAnotherInTheOrderTheyWereQueued()
    {
        var queue = CreateQueue();
        var log = new List<string>();
        var running = 0;
        var mostAtOnce = 0;

        Func<Task<Result>> Send(string name) => async () =>
        {
            mostAtOnce = Math.Max(mostAtOnce, Interlocked.Increment(ref running));
            log.Add($"start {name}");
            await Task.Delay(5);
            log.Add($"end {name}");
            Interlocked.Decrement(ref running);

            return Result.Ok();
        };

        // Queued before the worker runs: what waits is not lost.
        queue.TryEnqueue(MailKind.AuditMetrics, Send("1")).Should().BeTrue();
        queue.TryEnqueue(MailKind.ErrorReport, Send("2")).Should().BeTrue();
        queue.TryEnqueue(MailKind.AuditMetrics, Send("3")).Should().BeTrue();

        await queue.StartAsync(CancellationToken.None);
        await queue.StopAsync(CancellationToken.None);

        log.Should().Equal("start 1", "end 1", "start 2", "end 2", "start 3", "end 3");
        mostAtOnce.Should().Be(1);
        _metrics.Of("ado_auditor.mail_sends").Should().HaveCount(3).And.OnlyContain(m => m.Tags["result"] == "sent");
        _logger.Entries.Should().BeEmpty();
    }

    [Test]
    public async Task SendsAMailThatIsQueuedWhileTheWorkerRuns()
    {
        var queue = CreateQueue();
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await queue.StartAsync(CancellationToken.None);

        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => sent.SetResult())).Should().BeTrue();

        await sent.Task.WaitAsync(Patience);
        await queue.StopAsync(CancellationToken.None);
    }

    // --- a full queue ---

    [Test]
    public async Task DropsAMailWhenTheQueueIsFullAndCountsIt()
    {
        var queue = CreateQueue(capacity: 2);
        var sent = 0;

        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => sent++)).Should().BeTrue();
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => sent++)).Should().BeTrue();
        queue.TryEnqueue(MailKind.ErrorReport, Sends(() => sent++)).Should().BeFalse("the queue holds two and nobody works it off");

        _metrics.Of("ado_auditor.mails_dropped")
            .Should()
            .ContainSingle()
            .Which.Should().Match<MetricRecorder.RecordedMeasurement>(m =>
                m.Value == 1 && m.Tags["mail"] == "error_report" && m.Tags["reason"] == "queue_full");
        _logger.Entries
            .Should()
            .ContainSingle(entry => entry.Level == LogLevel.Warning)
            .Which.Message.Should().Contain("error report").And.Contain("full");

        await queue.StartAsync(CancellationToken.None);
        await queue.StopAsync(CancellationToken.None);

        sent.Should().Be(2, "the dropped mail is gone, the queued ones are not");
    }

    [Test]
    public async Task TakesMailsAgainOnceTheWorkerHasMadeRoom()
    {
        var queue = CreateQueue(capacity: 1);
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => first.SetResult())).Should().BeTrue();
        queue.TryEnqueue(MailKind.AuditMetrics, Sends()).Should().BeFalse();

        await queue.StartAsync(CancellationToken.None);
        await first.Task.WaitAsync(Patience);

        queue.TryEnqueue(MailKind.AuditMetrics, Sends()).Should().BeTrue();
        await queue.StopAsync(CancellationToken.None);
    }

    // --- a send that fails ---

    [Test]
    public async Task LogsAFailedSendAsAnErrorCountsItAndGoesOnWithTheNextMail()
    {
        var queue = CreateQueue();
        var next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        queue.TryEnqueue(MailKind.AuditMetrics, () => Task.FromResult(Result.Fail("mail service unavailable")));
        queue.TryEnqueue(MailKind.ErrorReport, Sends(() => next.SetResult()));

        await queue.StartAsync(CancellationToken.None);
        await next.Task.WaitAsync(Patience);
        await queue.StopAsync(CancellationToken.None);

        _logger.Entries
            .Should()
            .ContainSingle(entry => entry.Level == LogLevel.Error)
            .Which.Message.Should().Contain("audit metrics").And.Contain("mail service unavailable");
        _metrics.Of("ado_auditor.mail_sends")
            .Select(m => (m.Tags["mail"], m.Tags["result"]))
            .Should()
            .Equal(("audit_metrics", "failed"), ("error_report", "sent"));
    }

    [Test]
    public async Task LogsAnExceptionFromTheSendInsteadOfLosingItAndGoesOn()
    {
        // A discarded task takes its exception with it. This is the case that used to
        // vanish without anyone ever seeing it.
        var queue = CreateQueue();
        var next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        queue.TryEnqueue(MailKind.ErrorReport, async () =>
        {
            await Task.Yield();
            throw new InvalidOperationException("boom");
        });
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => next.SetResult()));

        await queue.StartAsync(CancellationToken.None);
        await next.Task.WaitAsync(Patience);
        await queue.StopAsync(CancellationToken.None);

        _logger.Entries
            .Should()
            .ContainSingle(entry => entry.Level == LogLevel.Error)
            .Which.Message.Should().Contain("error report");
    }

    [Test]
    public async Task KeepsAnExceptionThrownWhileStartingTheSendAwayFromTheCaller()
    {
        // The send is queued in a finally block and in the exception handler. An exception
        // escaping from there would replace the response the user is owed.
        var queue = CreateQueue();
        var next = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        var act = () => queue.TryEnqueue(MailKind.AuditMetrics, () => throw new ArgumentException("receiver is missing"));
        act.Should().NotThrow();
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => next.SetResult()));

        await queue.StartAsync(CancellationToken.None);
        await next.Task.WaitAsync(Patience);
        await queue.StopAsync(CancellationToken.None);

        _logger.Entries.Should().ContainSingle(entry => entry.Level == LogLevel.Error);
    }

    [Test]
    public async Task ToleratesASendThatReportsNothing()
    {
        var queue = CreateQueue();
        queue.TryEnqueue(MailKind.AuditMetrics, () => Task.FromResult<Result>(null!));

        await queue.StartAsync(CancellationToken.None);
        await queue.StopAsync(CancellationToken.None);

        _logger.Entries.Should().BeEmpty();
    }

    // --- shutdown ---

    [Test]
    public async Task SendsWhatIsQueuedBeforeTheStopIsDone()
    {
        var queue = CreateQueue();
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sent = 0;

        queue.TryEnqueue(MailKind.AuditMetrics, async () =>
        {
            started.SetResult();
            await release.Task;
            Interlocked.Increment(ref sent);

            return Result.Ok();
        });
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => Interlocked.Increment(ref sent)));
        queue.TryEnqueue(MailKind.ErrorReport, Sends(() => Interlocked.Increment(ref sent)));

        await queue.StartAsync(CancellationToken.None);
        await started.Task.WaitAsync(Patience);

        var stop = queue.StopAsync(CancellationToken.None);

        await Task.Delay(100);
        stop.IsCompleted.Should().BeFalse("the first mail is still being sent");

        release.SetResult();
        await stop.WaitAsync(Patience);

        sent.Should().Be(3);
        _logger.Entries.Should().BeEmpty();
    }

    [Test]
    public async Task StopsAcceptingMailsWhenTheStopBegins()
    {
        var queue = CreateQueue();
        await queue.StartAsync(CancellationToken.None);

        var stop = queue.StopAsync(CancellationToken.None);
        await stop.WaitAsync(Patience);

        queue.TryEnqueue(MailKind.AuditMetrics, Sends()).Should().BeFalse();

        _metrics.Of("ado_auditor.mails_dropped")
            .Should()
            .ContainSingle()
            .Which.Tags["reason"].Should().Be("shutting_down");
        _logger.Entries
            .Should()
            .ContainSingle(entry => entry.Level == LogLevel.Warning)
            .Which.Message.Should().Contain("shutting down");
    }

    [Test]
    public async Task GivesUpWhenASendHangsAndTheTimeForTheStopIsUp()
    {
        var queue = CreateQueue();
        var hang = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sentAfterTheHang = 0;

        queue.TryEnqueue(MailKind.AuditMetrics, async () =>
        {
            started.SetResult();
            await hang.Task;

            return Result.Ok();
        });
        queue.TryEnqueue(MailKind.AuditMetrics, Sends(() => Interlocked.Increment(ref sentAfterTheHang)));
        queue.TryEnqueue(MailKind.ErrorReport, Sends(() => Interlocked.Increment(ref sentAfterTheHang)));

        await queue.StartAsync(CancellationToken.None);
        await started.Task.WaitAsync(Patience);

        using var timeUp = new CancellationTokenSource(TimeSpan.FromMilliseconds(200));
        await queue.StopAsync(timeUp.Token).WaitAsync(Patience);

        _logger.Entries
            .Should()
            .ContainSingle(entry => entry.Level == LogLevel.Warning)
            .Which.Message.Should().Contain("2 mails were given up");

        // Once the hanging send comes back, the worker does not carry on with the rest.
        hang.SetResult();
        await Task.Delay(200);

        sentAfterTheHang.Should().Be(0);
    }

    [Test]
    public async Task StoppingAQueueThatNeverStartedIsHarmless()
    {
        var queue = CreateQueue();

        await queue.StopAsync(CancellationToken.None);

        queue.TryEnqueue(MailKind.AuditMetrics, Sends()).Should().BeFalse();
    }

    // --- misuse ---

    [Test]
    public void RefusesAMissingSend()
    {
        var queue = CreateQueue();

        var act = () => queue.TryEnqueue(MailKind.AuditMetrics, null!);

        act.Should().Throw<ArgumentNullException>();
    }

    [Test]
    public void RefusesAQueueThatCouldNotHoldAMail()
    {
        var act = () => CreateQueue(capacity: 0);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Test]
    public void TheMailsHaveANameForTheLogAndForTheCounters()
    {
        MailKind.AuditMetrics.Describe().Should().Be("audit metrics");
        MailKind.ErrorReport.Describe().Should().Be("error report");
        MailKind.AuditMetrics.ToTagValue().Should().Be("audit_metrics");
        MailKind.ErrorReport.ToTagValue().Should().Be("error_report");

        var unknown = (MailKind)99;
        ((Action)(() => unknown.Describe())).Should().Throw<ArgumentOutOfRangeException>();
        ((Action)(() => unknown.ToTagValue())).Should().Throw<ArgumentOutOfRangeException>();
    }
}