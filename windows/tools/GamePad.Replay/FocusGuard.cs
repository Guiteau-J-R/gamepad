using System.Runtime.InteropServices;
using GamePad.Input;

namespace GamePad.Replay;

/// <summary>
/// Protects the window the tool was started from (usually a terminal): while it is in the foreground,
/// presses, clicks and moves are dropped and the run is stopped. Releases always go through, so
/// nothing can stay held. Without this, a script typing "text + Enter" into a terminal runs a command.
/// </summary>
public sealed partial class FocusGuardSink : IInputSink
{
    private readonly IInputSink _inner;
    private readonly Func<nint> _foreground;
    private readonly nint _protected;
    private readonly Action _onBlocked;
    private readonly List<InputAction> _allowed = [];

    public FocusGuardSink(IInputSink inner, Action onBlocked, Func<nint>? foreground = null)
    {
        _inner = inner;
        _onBlocked = onBlocked;
        _foreground = foreground ?? GetForegroundWindow;
        _protected = _foreground();
    }

    /// <summary>True once input was blocked because the protected window had focus.</summary>
    public bool Blocked { get; private set; }

    public void Send(ReadOnlySpan<InputAction> actions)
    {
        if (_protected == 0 || _foreground() != _protected)
        {
            _inner.Send(actions);
            return;
        }

        _allowed.Clear();
        foreach (var a in actions)
        {
            if (a.Kind is InputActionKind.KeyUp or InputActionKind.ButtonUp)
            {
                _allowed.Add(a);
            }
        }

        if (_allowed.Count > 0)
        {
            _inner.Send(CollectionsMarshal.AsSpan(_allowed));
        }

        if (_allowed.Count < actions.Length && !Blocked)
        {
            Blocked = true;
            _onBlocked();
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();
}
