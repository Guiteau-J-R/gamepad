using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Replay;

/// <summary>Waits until a timestamp. Real mode sleeps; dry-run mode just advances a manual clock.</summary>
public interface IReplayClock
{
    TimeProvider Time { get; }

    void WaitUntil(long timestamp, CancellationToken token);
}

public sealed class ReplayStats
{
    public int PacketsSent { get; set; }
    public int PacketsLost { get; set; }
    public int PacketsRejected { get; set; }
    public int Timeouts { get; set; }
}

/// <summary>
/// Plays a script the way the phone would: keeps an input state, sends it as encoded state packets
/// (8 ms while active, 50 ms while idle, immediately on key/button changes), and feeds each packet,
/// decoded, to the <see cref="InputStateManager"/>. Also runs the timeout check every tick.
/// </summary>
public sealed class ReplayRunner(InputStateManager manager, IReplayClock clock, KeyNames keyNames, TextWriter log)
{
    private const uint Session = 1;
    private static readonly TimeSpan Tick = TimeSpan.FromMilliseconds(ProtocolActiveIntervalMs);
    private const int ProtocolActiveIntervalMs = 8;
    private const int ProtocolIdleIntervalMs = 50;
    private const int TypeHoldMs = 40;
    private const int TypeGapMs = 40;

    private readonly byte[] _buffer = new byte[ProtocolConstants.PacketSize];
    private InputState _state;
    private uint _seq;
    private int _pendingLoss;
    private long _start;
    private long _now;
    private long _lastSent;
    private bool _moving;

    public ReplayStats Stats { get; } = new();

    public void Run(IReadOnlyList<ScriptCommand> commands, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(commands);
        _now = _start = clock.Time.GetTimestamp();
        manager.BeginSession(Session);
        try
        {
            Send();
            foreach (var command in commands)
            {
                token.ThrowIfCancellationRequested();
                Execute(command, token);
            }

            Hold(100, token);
        }
        finally
        {
            manager.EndSession();
        }
    }

    private void Execute(ScriptCommand command, CancellationToken token)
    {
        switch (command)
        {
            case WaitCommand w:
                Hold(w.Milliseconds, token);
                break;
            case PressCommand p:
                SetInput(p.Input, p.Down);
                Send();
                break;
            case TapCommand t:
                SetInput(t.Input, true);
                Send();
                Hold(t.Milliseconds, token);
                SetInput(t.Input, false);
                Send();
                break;
            case TypeCommand t:
                TypeText(t.Text, token);
                break;
            case MoveCommand m:
                Move(m, token);
                break;
            case ScrollCommand s:
                _state = _state with
                {
                    ScrollV = unchecked(_state.ScrollV + (s.Vertical * 120)),
                    ScrollH = unchecked(_state.ScrollH + (s.Horizontal * 120)),
                };
                Send();
                break;
            case LoseCommand l:
                _pendingLoss += l.Packets;
                break;
            case SilenceCommand s:
                Silence(s.Milliseconds, token);
                break;
            case ReleaseCommand:
                _state = _state with { Keys = KeyBitmap.Empty, Buttons = MouseButtons.None };
                Send();
                break;
            case EchoCommand e:
                log.WriteLine($"[{Elapsed(),6} ms] {e.Text}");
                break;
            default:
                throw new InvalidOperationException($"Unhandled command {command}");
        }
    }

    private void TypeText(string text, CancellationToken token)
    {
        var shift = new ScriptInput(keyNames.Key("ShiftLeft"), MouseButtons.None);
        foreach (var c in text)
        {
            var (code, needsShift) = TypingMap.Map(c);
            var key = new ScriptInput(keyNames.Key(code), MouseButtons.None);
            if (needsShift)
            {
                SetInput(shift, true);
                Send();
            }

            SetInput(key, true);
            Send();
            Hold(TypeHoldMs, token);
            SetInput(key, false);
            if (needsShift)
            {
                SetInput(shift, false);
            }

            Send();
            Hold(TypeGapMs, token);
        }
    }

    private void Move(MoveCommand m, CancellationToken token)
    {
        var ticks = Math.Max(1, (int)Math.Ceiling(m.Milliseconds / (double)ProtocolActiveIntervalMs));
        int sentX = 0, sentY = 0;
        _moving = true;
        for (var i = 1; i <= ticks; i++)
        {
            var targetX = (int)Math.Round(m.Dx * (i / (double)ticks));
            var targetY = (int)Math.Round(m.Dy * (i / (double)ticks));
            _state = _state with
            {
                MoveX = unchecked(_state.MoveX + targetX - sentX),
                MoveY = unchecked(_state.MoveY + targetY - sentY),
            };
            (sentX, sentY) = (targetX, targetY);
            if (i == 1)
            {
                Send();
            }
            else
            {
                Advance(token);
                Send();
            }
        }

        _moving = false;
    }

    /// <summary>Keeps the current state for <paramref name="milliseconds"/>, sending at the protocol rate.</summary>
    private void Hold(int milliseconds, CancellationToken token)
    {
        var end = _now + ToTimestamp(milliseconds);
        while (_now < end)
        {
            token.ThrowIfCancellationRequested();
            Advance(token, end);
            var interval = IsActive() ? ProtocolActiveIntervalMs : ProtocolIdleIntervalMs;
            if (_now - _lastSent >= ToTimestamp(interval))
            {
                Send();
            }
        }
    }

    private void Silence(int milliseconds, CancellationToken token)
    {
        log.WriteLine($"[{Elapsed(),6} ms] -- phone silent for {milliseconds} ms --");
        var end = _now + ToTimestamp(milliseconds);
        while (_now < end)
        {
            Advance(token, end);
        }

        _lastSent = _now;
    }

    /// <summary>Moves time forward by one tick (or to <paramref name="limit"/>) and runs the timeout check.</summary>
    private void Advance(CancellationToken token, long limit = long.MaxValue)
    {
        _now = Math.Min(_now + ToTimestamp(Tick), limit);
        clock.WaitUntil(_now, token);
        if (manager.CheckTimeout())
        {
            Stats.Timeouts++;
            log.WriteLine($"[{Elapsed(),6} ms] -- PC: no packet for {ProtocolConstants.InputTimeout.TotalMilliseconds} ms, released all inputs --");
        }
    }

    private void Send()
    {
        _seq++;
        _lastSent = _now;
        var packet = new StatePacket(Session, _seq, _state);
        StatePacketCodec.Write(packet, _buffer);
        if (_pendingLoss > 0)
        {
            _pendingLoss--;
            Stats.PacketsLost++;
            log.WriteLine($"[{Elapsed(),6} ms] -- packet {_seq} lost --");
            return;
        }

        Stats.PacketsSent++;
        if (!StatePacketCodec.TryRead(_buffer, out var decoded) || manager.Apply(decoded) != ApplyResult.Accepted)
        {
            Stats.PacketsRejected++;
        }
    }

    private void SetInput(ScriptInput input, bool down)
    {
        if (input.Key is { } key)
        {
            _state = _state with { Keys = down ? _state.Keys.With(key) : _state.Keys.Without(key) };
        }
        else
        {
            _state = _state with { Buttons = down ? _state.Buttons | input.Button : _state.Buttons & ~input.Button };
        }
    }

    private bool IsActive() => _moving || !_state.Keys.IsEmpty || _state.Buttons != MouseButtons.None;

    private long ToTimestamp(int milliseconds) => ToTimestamp(TimeSpan.FromMilliseconds(milliseconds));

    private long ToTimestamp(TimeSpan span) => (long)(span.TotalSeconds * clock.Time.TimestampFrequency);

    private long Elapsed() => (long)clock.Time.GetElapsedTime(_start, _now).TotalMilliseconds;
}
