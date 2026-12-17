using System.Diagnostics;
using System.Runtime.InteropServices;

namespace GamePad.Replay;

/// <summary>Real time. Raises the Windows timer resolution to 1 ms so 8 ms ticks stay accurate.</summary>
public sealed partial class RealClock : IReplayClock, IDisposable
{
    public RealClock() => _ = TimeBeginPeriod(1);

    public TimeProvider Time => TimeProvider.System;

    public void WaitUntil(long timestamp, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            var remaining = Time.GetElapsedTime(Time.GetTimestamp(), timestamp);
            if (remaining <= TimeSpan.Zero)
            {
                return;
            }

            if (remaining > TimeSpan.FromMilliseconds(2))
            {
                Thread.Sleep(1);
            }
            else
            {
                Thread.SpinWait(50);
            }
        }
    }

    public void Dispose() => _ = TimeEndPeriod(1);

    [LibraryImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static partial uint TimeBeginPeriod(uint milliseconds);

    [LibraryImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static partial uint TimeEndPeriod(uint milliseconds);
}

/// <summary>Simulated time for dry runs and tests: waiting just moves the clock.</summary>
public sealed class ManualClock : IReplayClock
{
    private readonly ManualTimeProvider _time = new();

    public TimeProvider Time => _time;

    public void WaitUntil(long timestamp, CancellationToken token) => _time.Set(timestamp);

    private sealed class ManualTimeProvider : TimeProvider
    {
        private long _now = Stopwatch.Frequency; // start at 1 s, any positive value works

        public override long TimestampFrequency => Stopwatch.Frequency;

        public override long GetTimestamp() => Interlocked.Read(ref _now);

        public void Set(long timestamp)
        {
            if (timestamp > _now)
            {
                Interlocked.Exchange(ref _now, timestamp);
            }
        }
    }
}
