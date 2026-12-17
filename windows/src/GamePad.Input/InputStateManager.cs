using System.Runtime.InteropServices;
using GamePad.Core.Protocol;

namespace GamePad.Input;

public enum ApplyResult
{
    Accepted,
    NoSession,
    WrongSession,
    Stale,
}

/// <summary>
/// Holds the input state currently injected into Windows and applies incoming state packets
/// (protocol/PROTOCOL.md §2.4). Thread-safe: packets and the watchdog may arrive on different threads.
/// </summary>
/// <remarks>
/// Order of actions for one packet: movement and scrolling, then releases (keys, buttons), then
/// presses (keys, buttons). Movement first means a click or release lands where the finger was at
/// the end of the interval.
/// </remarks>
public sealed class InputStateManager : IDisposable
{
    private readonly Lock _gate = new();
    private readonly IInputSink _sink;
    private readonly TimeProvider _time;
    private readonly List<InputAction> _actions = new(16);

    private uint? _session;
    private bool _hasSequence;
    private uint _lastSequence;
    private bool _hasBaseline;
    private InputState _applied;
    private long _lastPacketTimestamp;

    public InputStateManager(IInputSink sink, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>Keys and buttons currently held down by this manager.</summary>
    public InputState Applied
    {
        get
        {
            lock (_gate)
            {
                return _applied;
            }
        }
    }

    public uint? Session
    {
        get
        {
            lock (_gate)
            {
                return _session;
            }
        }
    }

    /// <summary>Starts a session. Releases anything held from a previous one.</summary>
    public void BeginSession(uint session)
    {
        lock (_gate)
        {
            ReleaseAllCore();
            _session = session;
            _hasSequence = false;
            _lastPacketTimestamp = _time.GetTimestamp();
        }
    }

    /// <summary>Ends the session and releases every held key and button.</summary>
    public void EndSession()
    {
        lock (_gate)
        {
            ReleaseAllCore();
            _session = null;
        }
    }

    public ApplyResult Apply(in StatePacket packet)
    {
        lock (_gate)
        {
            if (_session is not { } session)
            {
                return ApplyResult.NoSession;
            }

            if (packet.Session != session)
            {
                return ApplyResult.WrongSession;
            }

            if (_hasSequence && packet.Sequence <= _lastSequence)
            {
                return ApplyResult.Stale;
            }

            _hasSequence = true;
            _lastSequence = packet.Sequence;
            _lastPacketTimestamp = _time.GetTimestamp();

            var next = packet.State;
            var previous = _hasBaseline
                ? _applied
                : _applied with { MoveX = next.MoveX, MoveY = next.MoveY, ScrollV = next.ScrollV, ScrollH = next.ScrollH };

            _actions.Clear();
            MouseInputProcessor.AppendMotion(previous, next, _actions);
            KeyboardInputProcessor.AppendReleases(previous.Keys, next.Keys, _actions);
            MouseInputProcessor.AppendReleases(previous.Buttons, next.Buttons, _actions);
            KeyboardInputProcessor.AppendPresses(previous.Keys, next.Keys, _actions);
            MouseInputProcessor.AppendPresses(previous.Buttons, next.Buttons, _actions);
            Flush();

            _applied = next;
            _hasBaseline = true;
            return ApplyResult.Accepted;
        }
    }

    /// <summary>
    /// Releases everything if no packet was accepted for <see cref="ProtocolConstants.InputTimeout"/>.
    /// The next packet becomes a new baseline. Returns true when inputs were released.
    /// </summary>
    public bool CheckTimeout()
    {
        lock (_gate)
        {
            if (_session is null || !_hasBaseline
                || _time.GetElapsedTime(_lastPacketTimestamp) < ProtocolConstants.InputTimeout)
            {
                return false;
            }

            ReleaseAllCore();
            return true;
        }
    }

    /// <summary>Releases every held key and button now. The session stays open.</summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            ReleaseAllCore();
        }
    }

    public void Dispose() => EndSession();

    private void ReleaseAllCore()
    {
        _actions.Clear();
        KeyboardInputProcessor.AppendReleases(_applied.Keys, KeyBitmap.Empty, _actions);
        MouseInputProcessor.AppendReleases(_applied.Buttons, MouseButtons.None, _actions);
        Flush();
        _applied = InputState.Empty;
        _hasBaseline = false;
    }

    private void Flush()
    {
        if (_actions.Count > 0)
        {
            _sink.Send(CollectionsMarshal.AsSpan(_actions));
        }
    }
}
