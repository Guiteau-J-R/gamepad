using GamePad.Core.Protocol;
using GamePad.Input;
using Microsoft.Extensions.Time.Testing;

namespace GamePad.Tests.Input;

public class InputWatchdogTests
{
    [Fact]
    public void Releases_held_inputs_within_550_ms_of_silence()
    {
        var sink = new RecordingSink();
        var time = new FakeTimeProvider();
        using var manager = new InputStateManager(sink, time);
        using var watchdog = new InputWatchdog(manager, time);
        var timedOut = 0;
        watchdog.TimedOut += (_, _) => timedOut++;

        manager.BeginSession(1);
        manager.Apply(new StatePacket(1, 1, InputState.Empty with { Keys = KeyBitmap.Of(0x11) }));

        time.Advance(TimeSpan.FromMilliseconds(450));
        Assert.Equal(0, timedOut);

        time.Advance(TimeSpan.FromMilliseconds(100));
        Assert.Equal(1, timedOut);
        Assert.Equal(InputAction.KeyUp(new KeyIndex(0x11)), sink.All.Last());
    }
}
