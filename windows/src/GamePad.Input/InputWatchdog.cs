namespace GamePad.Input;

/// <summary>Periodically asks the <see cref="InputStateManager"/> to release inputs after a silence.</summary>
public sealed class InputWatchdog : IDisposable
{
    public static readonly TimeSpan DefaultPeriod = TimeSpan.FromMilliseconds(50);

    private readonly ITimer _timer;

    public InputWatchdog(InputStateManager manager, TimeProvider? time = null, TimeSpan? period = null)
    {
        ArgumentNullException.ThrowIfNull(manager);
        var p = period ?? DefaultPeriod;
        _timer = (time ?? TimeProvider.System).CreateTimer(
            _ =>
            {
                if (manager.CheckTimeout())
                {
                    TimedOut?.Invoke(this, EventArgs.Empty);
                }
            },
            null,
            p,
            p);
    }

    /// <summary>Raised (on a timer thread) when held inputs were released because of a timeout.</summary>
    public event EventHandler? TimedOut;

    public void Dispose() => _timer.Dispose();
}
