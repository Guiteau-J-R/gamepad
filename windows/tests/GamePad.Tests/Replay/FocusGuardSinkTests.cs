using GamePad.Core.Protocol;
using GamePad.Input;
using GamePad.Replay;
using GamePad.Tests.Input;

namespace GamePad.Tests.Replay;

public class FocusGuardSinkTests
{
    private const nint Terminal = 100;
    private const nint Game = 200;

    private static readonly KeyIndex W = new(0x11);

    private readonly RecordingSink _inner = new();
    private nint _foreground = Terminal;
    private int _blockedCalls;

    private FocusGuardSink CreateGuard() => new(_inner, () => _blockedCalls++, () => _foreground);

    [Fact]
    public void Input_passes_when_another_window_has_focus()
    {
        var guard = CreateGuard();
        _foreground = Game;

        guard.Send([InputAction.KeyDown(W), InputAction.Move(5, 0)]);

        Assert.Equal([InputAction.KeyDown(W), InputAction.Move(5, 0)], _inner.All);
        Assert.False(guard.Blocked);
    }

    [Fact]
    public void Presses_and_moves_are_dropped_while_the_terminal_has_focus()
    {
        var guard = CreateGuard();

        guard.Send([InputAction.KeyDown(W), InputAction.Move(5, 0), InputAction.ButtonDown(MouseButtons.Left)]);

        Assert.Empty(_inner.Batches);
        Assert.True(guard.Blocked);
        Assert.Equal(1, _blockedCalls);
    }

    [Fact]
    public void Releases_always_pass_so_nothing_stays_held()
    {
        var guard = CreateGuard();
        _foreground = Game;
        guard.Send([InputAction.KeyDown(W)]);
        _foreground = Terminal; // user clicked back into the terminal

        guard.Send([InputAction.KeyUp(W), InputAction.ButtonUp(MouseButtons.Left), InputAction.KeyDown(new KeyIndex(0x1E))]);

        Assert.Equal([InputAction.KeyUp(W), InputAction.ButtonUp(MouseButtons.Left)], _inner.Last);
        Assert.Equal(1, _blockedCalls);
    }

    [Fact]
    public void Blocked_callback_fires_once()
    {
        var guard = CreateGuard();
        guard.Send([InputAction.KeyDown(W)]);
        guard.Send([InputAction.KeyDown(W)]);
        Assert.Equal(1, _blockedCalls);
    }
}
