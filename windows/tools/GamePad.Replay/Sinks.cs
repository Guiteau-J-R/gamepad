using GamePad.Input;

namespace GamePad.Replay;

/// <summary>Prints each batch of actions with a timestamp. Used for --dry-run and --verbose.</summary>
public sealed class LogSink(TextWriter log, TimeProvider time) : IInputSink
{
    private readonly long _start = time.GetTimestamp();

    public int ActionCount { get; private set; }

    public void Send(ReadOnlySpan<InputAction> actions)
    {
        ActionCount += actions.Length;
        var parts = new string[actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            parts[i] = actions[i].ToString();
        }

        log.WriteLine($"[{(long)time.GetElapsedTime(_start).TotalMilliseconds,6} ms] {string.Join(" | ", parts)}");
    }
}

public sealed class TeeSink(params IInputSink[] sinks) : IInputSink
{
    public void Send(ReadOnlySpan<InputAction> actions)
    {
        foreach (var sink in sinks)
        {
            sink.Send(actions);
        }
    }
}
