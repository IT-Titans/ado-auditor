using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AdoExport.Api.Tests.Hosting;

/// <summary>
/// Makes a test that expects the application not to start see the real reason every time.
/// </summary>
/// <remarks>
/// <para>
/// <c>WebApplicationFactory</c> runs <c>Program</c> on a thread of its own. As soon as the
/// application has built its host, that thread goes on to start it, while the thread of the
/// test only then begins to wait for the start: it asks the services of the host for the
/// application lifetime first. An application whose settings are invalid fails its start
/// within milliseconds and disposes its services. When that happens before the test has
/// asked, the test gets an <see cref="ObjectDisposedException" /> for the service provider
/// instead of the exception of the start. Which thread wins depends on the load of the
/// machine; under a full parallel run it was the wrong one in about one run of four.
/// </para>
/// <para>
/// The gate takes the race away. It registers a host lifetime whose
/// <see cref="IHostLifetime.WaitForStartAsync" /> is the first thing the host awaits when it
/// starts, before it validates its options, and holds the start there until the test is
/// waiting for it.
/// </para>
/// <para>
/// A factory uses it in two places: <see cref="Register" /> in <c>ConfigureTestServices</c>
/// and <see cref="Start" /> as its <c>CreateHost</c>.
/// </para>
/// </remarks>
internal sealed class StartGate
{
    private readonly TaskCompletionSource _open = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Registers the lifetime that holds the start of the host back.
    /// </summary>
    /// <param name="services">The services of the application under test.</param>
    public void Register(IServiceCollection services)
    {
        Guard.IsNotNull(services);

        services.AddSingleton<IHostLifetime>(new GatedLifetime(_open.Task));
    }

    /// <summary>
    /// Builds the host, begins to wait for its start, and only then lets it start.
    /// </summary>
    /// <param name="builder">The builder <c>WebApplicationFactory.CreateHost</c> is given.</param>
    /// <returns>The started host.</returns>
    public IHost Start(IHostBuilder builder)
    {
        Guard.IsNotNull(builder);

        var host = builder.Build();

        try
        {
            // Runs up to the point where it waits for the application, which is after it
            // has taken what it needs from the services of the host.
            var started = host.StartAsync();

            _open.TrySetResult();

            started.GetAwaiter().GetResult();
        }
        finally
        {
            // Also when beginning to wait failed: the application must not stay held.
            _open.TrySetResult();
        }

        return host;
    }

    private sealed class GatedLifetime(Task open) : IHostLifetime
    {
        public Task WaitForStartAsync(CancellationToken cancellationToken) => open.WaitAsync(cancellationToken);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}