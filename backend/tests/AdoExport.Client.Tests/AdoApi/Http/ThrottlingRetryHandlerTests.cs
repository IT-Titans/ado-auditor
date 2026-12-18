using System.Net;
using System.Net.Http.Headers;
using System.Text;

using AdoExport.Client.AdoApi;
using AdoExport.Client.AdoApi.Http;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AdoExport.Client.Tests.AdoApi.Http;

public class ThrottlingRetryHandlerTests
{
    private const string Url = "https://vssps.dev.azure.com/contoso/_apis/graph/users?api-version=7.1-preview.1";

    private static readonly DateTimeOffset Now = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);

    // ---- what is retried ----------------------------------------------------------------------

    [Test]
    public async Task A_429_followed_by_a_200_returns_the_200()
    {
        var harness = new Harness(Throttled(retryAfterSeconds: 3), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Sent.Should().HaveCount(2);
        harness.Waits.Should().Equal(TimeSpan.FromSeconds(3));
    }

    [Test]
    public async Task The_wait_named_in_Retry_After_is_honoured_as_a_number_of_seconds()
    {
        var harness = new Harness(Throttled(retryAfterSeconds: 7), Throttled(retryAfterSeconds: 2), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Waits.Should().Equal(TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(2));
    }

    [Test]
    public async Task The_wait_named_in_Retry_After_is_honoured_as_a_date()
    {
        var harness = new Harness(Throttled(retryAfterDate: Now.AddSeconds(9)), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Waits.Should().Equal(TimeSpan.FromSeconds(9));
    }

    [Test]
    public async Task A_date_in_the_past_means_no_wait()
    {
        var harness = new Harness(Throttled(retryAfterDate: Now.AddMinutes(-5)), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Waits.Should().Equal(TimeSpan.Zero);
    }

    [Test]
    public async Task Without_Retry_After_the_wait_starts_at_the_base_delay_and_doubles()
    {
        var configuration = new AdoApiConfiguration
        {
            MaxRetries = 3,
            RetryBaseDelay = TimeSpan.FromMilliseconds(10),
            MaxRetryDelay = TimeSpan.FromSeconds(1),
            MaxTotalRetryWait = TimeSpan.FromSeconds(10),
        };
        var harness = new Harness(configuration, Throttled(), Throttled(), Throttled(), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Waits.Should().Equal(TimeSpan.FromMilliseconds(10), TimeSpan.FromMilliseconds(20), TimeSpan.FromMilliseconds(40));
    }

    [TestCase(HttpStatusCode.OK)]
    [TestCase(HttpStatusCode.Unauthorized)]
    [TestCase(HttpStatusCode.Forbidden)]
    [TestCase(HttpStatusCode.NotFound)]
    [TestCase(HttpStatusCode.InternalServerError)]
    [TestCase(HttpStatusCode.ServiceUnavailable)]
    public async Task Other_statuses_are_returned_at_once(HttpStatusCode status)
    {
        var harness = new Harness(() => new HttpResponseMessage(status));

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(status);
        harness.Sent.Should().ContainSingle();
        harness.Waits.Should().BeEmpty();
    }

    [Test]
    public async Task A_request_with_a_body_is_not_retried()
    {
        // A body can only be read once, so a copy of the request could not be sent again.
        var harness = new Harness(Throttled(retryAfterSeconds: 1), Ok());

        using var response = await harness.SendAsync(new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        harness.Sent.Should().ContainSingle();
    }

    // ---- the bounds -----------------------------------------------------------------------------

    [Test]
    public async Task A_lasting_429_is_returned_after_the_allowed_retries()
    {
        var configuration = new AdoApiConfiguration { MaxRetries = 2 };
        var harness = new Harness(configuration, () => Throttled(retryAfterSeconds: 1)());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.Should().Be(TimeSpan.FromSeconds(1), "the caller gets the answer as Azure DevOps gave it");
        harness.Sent.Should().HaveCount(3, "one request and two retries");
        harness.Waits.Should().HaveCount(2);
    }

    [Test]
    public async Task Without_retries_a_429_is_returned_at_once()
    {
        var harness = new Harness(new AdoApiConfiguration { MaxRetries = 0 }, Throttled(retryAfterSeconds: 1), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        harness.Sent.Should().ContainSingle();
        harness.Waits.Should().BeEmpty();
    }

    [Test]
    public async Task A_wait_longer_than_the_longest_single_wait_is_not_taken()
    {
        // Coming back earlier would only be answered with another 429, and waiting that long would hold the
        // caller's request open. The caller gets the 429 and with it the time Azure DevOps named.
        var configuration = new AdoApiConfiguration { MaxRetryDelay = TimeSpan.FromSeconds(5) };
        var harness = new Harness(configuration, Throttled(retryAfterSeconds: 6), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        harness.Sent.Should().ContainSingle();
        harness.Waits.Should().BeEmpty();
    }

    [Test]
    public async Task A_wait_equal_to_the_longest_single_wait_is_taken()
    {
        var configuration = new AdoApiConfiguration { MaxRetryDelay = TimeSpan.FromSeconds(5) };
        var harness = new Harness(configuration, Throttled(retryAfterSeconds: 5), Ok());

        using var response = await harness.SendAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        harness.Waits.Should().Equal(TimeSpan.FromSeconds(5));
    }

    [Test]
    public async Task The_total_wait_is_bounded()
    {
        var configuration = new AdoApiConfiguration
        {
            MaxRetries = 10,
            MaxRetryDelay = TimeSpan.FromSeconds(5),
            MaxTotalRetryWait = TimeSpan.FromSeconds(12),
        };
        var harness = new Harness(configuration, () => Throttled(retryAfterSeconds: 5)());

        using var response = await harness.SendAsync();

        // 5 + 5 = 10 fits into 12 seconds, a third wait of 5 would make 15.
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        harness.Waits.Should().Equal(TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5));
        harness.Sent.Should().HaveCount(3);
    }

    // ---- cancellation ---------------------------------------------------------------------------

    [Test]
    public async Task A_cancellation_during_the_wait_ends_the_request_and_is_not_retried()
    {
        using var cts = new CancellationTokenSource();
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var harness = new Harness(
            (wait, token) =>
            {
                waiting.SetResult();
                return Task.Delay(Timeout.InfiniteTimeSpan, token);
            },
            Throttled(retryAfterSeconds: 1),
            Ok());

        var sending = harness.SendAsync(cancellationToken: cts.Token);
        await waiting.Task;
        await cts.CancelAsync();

        await FluentActions.Awaiting(() => sending).Should().ThrowAsync<OperationCanceledException>();
        harness.Sent.Should().ContainSingle("the cancelled request must not be sent again");
    }

    [Test]
    public async Task A_cancellation_of_the_running_request_is_passed_on_and_not_retried()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var harness = new Harness(() => throw new InvalidOperationException("must not be reached"));
        harness.ThrowWhenCancelled = true;

        await FluentActions.Awaiting(() => harness.SendAsync(cancellationToken: cts.Token)).Should().ThrowAsync<OperationCanceledException>();
        harness.Waits.Should().BeEmpty();
    }

    // ---- the copy that is sent again ------------------------------------------------------------

    [Test]
    public async Task A_retry_is_a_copy_of_the_request_with_the_same_address_and_headers()
    {
        var harness = new Harness(Throttled(retryAfterSeconds: 1), Ok());
        var request = new HttpRequestMessage(HttpMethod.Get, Url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", "c2VjcmV0");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Add("X-TFS-FedAuthRedirect", "Suppress");

        using var response = await harness.SendAsync(request);

        harness.Sent.Should().HaveCount(2);
        var retry = harness.Sent[1];
        retry.Should().NotBeSameAs(request, "a request message cannot be sent twice");
        retry.Method.Should().Be(HttpMethod.Get);
        retry.RequestUri.Should().Be(request.RequestUri);
        retry.Headers.Authorization.Should().Be(request.Headers.Authorization);
        retry.Headers.Accept.Should().Equal(request.Headers.Accept);
        retry.Headers.GetValues("X-TFS-FedAuthRedirect").Should().Equal("Suppress");
    }

    [Test]
    public async Task What_is_logged_about_a_retry_does_not_contain_the_credentials()
    {
        var logger = new ListLogger();
        var harness = new Harness(logger, Throttled(retryAfterSeconds: 1), Throttled(retryAfterSeconds: 99), Ok());
        var request = new HttpRequestMessage(HttpMethod.Get, Url + "&continuationToken=secret-continuation");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", "c2VjcmV0LXBhdA==");

        using var response = await harness.SendAsync(request);

        logger.Messages.Should().NotBeEmpty();
        logger.Messages.Should().AllSatisfy(message =>
        {
            message.Should().NotContain("c2VjcmV0LXBhdA==");
            message.Should().NotContain("secret-continuation");
            message.Should().NotContain("vssps.dev.azure.com");
        });
        logger.Levels.Should().Contain(LogLevel.Information).And.Contain(LogLevel.Warning);
    }

    // ---- construction -----------------------------------------------------------------------------

    [Test]
    public void Constructors_reject_missing_dependencies()
    {
        var options = Options.Create(new AdoApiConfiguration());
        var logger = NullLogger<ThrottlingRetryHandler>.Instance;

        FluentActions.Invoking(() => new ThrottlingRetryHandler(null!, options)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ThrottlingRetryHandler(logger, null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ThrottlingRetryHandler(logger, options, null!, (_, _) => Task.CompletedTask)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => new ThrottlingRetryHandler(logger, options, TimeProvider.System, null!)).Should().Throw<ArgumentNullException>();
    }

    [Test]
    public async Task The_public_constructor_waits_for_real()
    {
        // The only test that does not replace the wait. The base delay is small enough not to cost anything.
        var configuration = new AdoApiConfiguration { RetryBaseDelay = TimeSpan.FromMilliseconds(1) };
        var responses = new Queue<HttpResponseMessage>([new HttpResponseMessage(HttpStatusCode.TooManyRequests), new HttpResponseMessage(HttpStatusCode.OK)]);
        using var handler = new ThrottlingRetryHandler(NullLogger<ThrottlingRetryHandler>.Instance, Options.Create(configuration))
        {
            InnerHandler = new StubHttpMessageHandlerOfMessages(_ => responses.Dequeue()),
        };
        using var client = new HttpClient(handler);

        using var response = await client.GetAsync(Url);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---- helpers ----------------------------------------------------------------------------------

    private static Func<HttpResponseMessage> Ok() => () => new HttpResponseMessage(HttpStatusCode.OK);

    private static Func<HttpResponseMessage> Throttled(int? retryAfterSeconds = null, DateTimeOffset? retryAfterDate = null) => () =>
    {
        var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
        if (retryAfterSeconds is not null)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(retryAfterSeconds.Value));
        }
        else if (retryAfterDate is not null)
        {
            response.Headers.RetryAfter = new RetryConditionHeaderValue(retryAfterDate.Value);
        }

        return response;
    };

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class StubHttpMessageHandlerOfMessages(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }

    private sealed class ListLogger : ILogger<ThrottlingRetryHandler>
    {
        private readonly List<(LogLevel Level, string Message)> _entries = [];

        public IReadOnlyList<string> Messages
        {
            get { lock (_entries) { return _entries.Select(e => e.Message).ToArray(); } }
        }

        public IReadOnlyList<LogLevel> Levels
        {
            get { lock (_entries) { return _entries.Select(e => e.Level).ToArray(); } }
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (_entries)
            {
                _entries.Add((logLevel, formatter(state, exception)));
            }
        }
    }

    /// <summary>
    /// A handler under test in front of an inner handler that answers from a script and keeps the requests it got.
    /// The last scripted answer is repeated when the script runs out.
    /// </summary>
    private sealed class Harness
    {
        private readonly Queue<Func<HttpResponseMessage>> _script;

        private readonly Func<HttpResponseMessage> _last;

        private readonly List<HttpRequestMessage> _sent = [];

        private readonly List<TimeSpan> _waits = [];

        private readonly HttpMessageInvoker _invoker;

        public Harness(params Func<HttpResponseMessage>[] script)
            : this(new AdoApiConfiguration(), null, null, script)
        {
        }

        public Harness(AdoApiConfiguration configuration, params Func<HttpResponseMessage>[] script)
            : this(configuration, null, null, script)
        {
        }

        public Harness(ILogger<ThrottlingRetryHandler> logger, params Func<HttpResponseMessage>[] script)
            : this(new AdoApiConfiguration(), logger, null, script)
        {
        }

        public Harness(Func<TimeSpan, CancellationToken, Task> delay, params Func<HttpResponseMessage>[] script)
            : this(new AdoApiConfiguration(), null, delay, script)
        {
        }

        private Harness(
            AdoApiConfiguration configuration,
            ILogger<ThrottlingRetryHandler>? logger,
            Func<TimeSpan, CancellationToken, Task>? delay,
            Func<HttpResponseMessage>[] script)
        {
            _script = new Queue<Func<HttpResponseMessage>>(script);
            _last = script[^1];

            var inner = new RecordingHandler(this);
            var handler = new ThrottlingRetryHandler(
                logger ?? NullLogger<ThrottlingRetryHandler>.Instance,
                Options.Create(configuration),
                new FixedTimeProvider(Now),
                delay ?? ((wait, _) =>
                {
                    lock (_waits)
                    {
                        _waits.Add(wait);
                    }

                    return Task.CompletedTask;
                }))
            {
                InnerHandler = inner,
            };
            _invoker = new HttpMessageInvoker(handler);
        }

        public bool ThrowWhenCancelled { get; set; }

        public IReadOnlyList<HttpRequestMessage> Sent => _sent;

        public IReadOnlyList<TimeSpan> Waits => _waits;

        public Task<HttpResponseMessage> SendAsync(HttpRequestMessage? request = null, CancellationToken cancellationToken = default)
            => _invoker.SendAsync(request ?? new HttpRequestMessage(HttpMethod.Get, Url), cancellationToken);

        private sealed class RecordingHandler(Harness harness) : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (harness.ThrowWhenCancelled)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                }

                lock (harness._sent)
                {
                    harness._sent.Add(request);
                }

                var next = harness._script.Count > 0 ? harness._script.Dequeue() : harness._last;
                return Task.FromResult(next());
            }
        }
    }
}
