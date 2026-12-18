namespace AdoExport.Api.Tests.Repositories;

/// <summary>
/// Measures how many callers are inside <see cref="EnterAsync" /> at the same time.
/// </summary>
/// <remarks>
/// The first callers are held until <c>saturation</c> of them are inside at once, so that a limit
/// which is too low shows up as a timeout instead of passing unnoticed. Everybody then stays inside
/// for a short moment, so that a limit which is too high shows up as a peak above the expected one.
/// </remarks>
internal sealed class ConcurrencyProbe(int saturation)
{
    private static readonly TimeSpan SaturationTimeout = TimeSpan.FromSeconds(5);

    private readonly TaskCompletionSource _saturated = new(TaskCreationOptions.RunContinuationsAsynchronously);

    private int _current;

    private int _peak;

    public int Peak => Volatile.Read(ref _peak);

    public bool Saturated => _saturated.Task.IsCompletedSuccessfully;

    public async Task EnterAsync()
    {
        var current = Interlocked.Increment(ref _current);

        int peak;
        while (current > (peak = Volatile.Read(ref _peak)))
        {
            Interlocked.CompareExchange(ref _peak, current, peak);
        }

        if (current >= saturation)
        {
            _saturated.TrySetResult();
        }

        try
        {
            await Task.WhenAny(_saturated.Task, Task.Delay(SaturationTimeout)).ConfigureAwait(false);
            await Task.Delay(20).ConfigureAwait(false);
        }
        finally
        {
            Interlocked.Decrement(ref _current);
        }
    }
}
