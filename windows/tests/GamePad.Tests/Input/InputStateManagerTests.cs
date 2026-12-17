using GamePad.Core.Protocol;
using GamePad.Input;
using Microsoft.Extensions.Time.Testing;

namespace GamePad.Tests.Input;

public sealed class InputStateManagerTests : IDisposable
{
    private static readonly KeyIndex W = new(0x11);
    private static readonly KeyIndex Shift = new(0x2A);
    private static readonly KeyIndex Up = new(0xC8);

    private readonly RecordingSink _sink = new();
    private readonly FakeTimeProvider _time = new();
    private readonly InputStateManager _manager;

    public InputStateManagerTests()
    {
        _manager = new InputStateManager(_sink, _time);
        _manager.BeginSession(1);
    }

    public void Dispose() => _manager.Dispose();

    private static StatePacket P(uint seq, InputState state, uint session = 1) => new(session, seq, state);

    private static InputState S(KeyBitmap keys = default, MouseButtons buttons = MouseButtons.None, int x = 0, int y = 0, int v = 0) =>
        new(keys, buttons, x, y, v, 0);

    [Fact]
    public void Packets_without_a_session_are_rejected()
    {
        var manager = new InputStateManager(_sink, _time);
        Assert.Equal(ApplyResult.NoSession, manager.Apply(P(1, S(KeyBitmap.Of(0x11)))));
        Assert.Empty(_sink.Batches);
    }

    [Fact]
    public void First_packet_is_a_baseline_for_counters_but_presses_held_keys()
    {
        Assert.Equal(ApplyResult.Accepted, _manager.Apply(P(1, S(KeyBitmap.Of(0x11), x: 5000, y: -300))));
        Assert.Equal([InputAction.KeyDown(W)], _sink.All);
    }

    [Fact]
    public void One_packet_gives_motion_then_releases_then_presses()
    {
        _manager.Apply(P(1, S(KeyBitmap.Of(0x11, 0x2A), MouseButtons.Left)));
        _sink.Clear();

        _manager.Apply(P(2, S(KeyBitmap.Of(0x11, 0xC8), MouseButtons.Right, x: 10, y: -4, v: 120)));

        Assert.Equal(
            [
                InputAction.Move(10, -4),
                InputAction.Scroll(120),
                InputAction.KeyUp(Shift),
                InputAction.ButtonUp(MouseButtons.Left),
                InputAction.KeyDown(Up),
                InputAction.ButtonDown(MouseButtons.Right),
            ],
            _sink.Last);
        Assert.Single(_sink.Batches); // one SendInput call per packet
    }

    [Fact]
    public void Unchanged_state_injects_nothing()
    {
        _manager.Apply(P(1, S(KeyBitmap.Of(0x11))));
        _sink.Clear();
        _manager.Apply(P(2, S(KeyBitmap.Of(0x11))));
        Assert.Empty(_sink.Batches);
    }

    [Theory]
    [InlineData(5u)] // duplicate
    [InlineData(4u)] // reordered
    public void Old_or_duplicate_sequence_numbers_are_dropped(uint seq)
    {
        _manager.Apply(P(5, S()));
        Assert.Equal(ApplyResult.Stale, _manager.Apply(P(seq, S(KeyBitmap.Of(0x11)))));
        Assert.Empty(_sink.Batches);
    }

    [Fact]
    public void Wrong_session_is_dropped()
    {
        Assert.Equal(ApplyResult.WrongSession, _manager.Apply(P(1, S(KeyBitmap.Of(0x11)), session: 2)));
        Assert.Empty(_sink.Batches);
    }

    [Fact]
    public void Lost_packets_lose_no_movement()
    {
        _manager.Apply(P(1, S(x: 100)));
        // packets 2 and 3 (x = 104, 108) lost
        _manager.Apply(P(4, S(x: 112)));
        Assert.Equal([InputAction.Move(12, 0)], _sink.All);
    }

    [Fact]
    public void Counter_wrap_around_gives_a_small_delta()
    {
        _manager.Apply(P(1, S(x: int.MaxValue - 1)));
        _manager.Apply(P(2, S(x: int.MinValue + 1)));
        Assert.Equal([InputAction.Move(3, 0)], _sink.All);
    }

    [Fact]
    public void Silence_of_500_ms_releases_everything_and_next_packet_is_a_new_baseline()
    {
        _manager.Apply(P(1, S(KeyBitmap.Of(0x11), MouseButtons.Left, x: 50)));
        _sink.Clear();

        _time.Advance(TimeSpan.FromMilliseconds(499));
        Assert.False(_manager.CheckTimeout());
        _time.Advance(TimeSpan.FromMilliseconds(1));
        Assert.True(_manager.CheckTimeout());
        Assert.Equal([InputAction.KeyUp(W), InputAction.ButtonUp(MouseButtons.Left)], _sink.Last);
        Assert.Equal(InputState.Empty, _manager.Applied);
        Assert.False(_manager.CheckTimeout()); // only once

        _sink.Clear();
        _manager.Apply(P(2, S(KeyBitmap.Of(0x11), MouseButtons.Left, x: 400)));
        Assert.Equal([InputAction.KeyDown(W), InputAction.ButtonDown(MouseButtons.Left)], _sink.Last); // no jump of 350 px
    }

    [Fact]
    public void Timeout_does_nothing_before_the_first_packet()
    {
        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.False(_manager.CheckTimeout());
    }

    [Fact]
    public void Ending_the_session_releases_held_keys_and_buttons()
    {
        _manager.Apply(P(1, S(KeyBitmap.Of(0x11, 0xC8), MouseButtons.Right | MouseButtons.X1)));
        _sink.Clear();

        _manager.EndSession();

        Assert.Equal(
            [InputAction.KeyUp(W), InputAction.KeyUp(Up), InputAction.ButtonUp(MouseButtons.Right), InputAction.ButtonUp(MouseButtons.X1)],
            _sink.Last);
        Assert.Equal(ApplyResult.NoSession, _manager.Apply(P(2, S())));
    }

    [Fact]
    public void Dispose_releases_held_inputs()
    {
        _manager.Apply(P(1, S(KeyBitmap.Of(0x11))));
        _sink.Clear();
        _manager.Dispose();
        Assert.Equal([InputAction.KeyUp(W)], _sink.All);
    }

    [Fact]
    public void A_new_session_releases_the_previous_one_and_resets_sequence_numbers()
    {
        _manager.Apply(P(100, S(KeyBitmap.Of(0x11))));
        _sink.Clear();

        _manager.BeginSession(2);
        Assert.Equal([InputAction.KeyUp(W)], _sink.All);
        Assert.Equal(ApplyResult.Accepted, _manager.Apply(P(1, S(), session: 2)));
    }

    [Fact]
    public void Release_all_with_nothing_held_injects_nothing()
    {
        _manager.ReleaseAll();
        Assert.Empty(_sink.Batches);
    }
}
