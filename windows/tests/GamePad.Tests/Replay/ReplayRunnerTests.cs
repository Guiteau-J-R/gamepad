using GamePad.Core.Protocol;
using GamePad.Input;
using GamePad.Replay;
using GamePad.Tests.Input;

namespace GamePad.Tests.Replay;

public class ReplayRunnerTests
{
    private static readonly KeyNames Keys = KeyNames.LoadDefault();

    public static TheoryData<string> SampleScripts()
    {
        var data = new TheoryData<string>();
        foreach (var f in Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "scripts"), "*.gpr"))
        {
            data.Add(Path.GetFileName(f));
        }
        return data;
    }

    private static (RecordingSink Sink, ReplayRunner Runner) Run(string script)
    {
        var sink = new RecordingSink();
        var clock = new ManualClock();
        var manager = new InputStateManager(sink, clock.Time);
        var runner = new ReplayRunner(manager, clock, Keys, TextWriter.Null);
        runner.Run(ReplayScript.Parse(script, Keys));
        return (sink, runner);
    }

    [Theory]
    [MemberData(nameof(SampleScripts))]
    public void Sample_script_parses_and_leaves_nothing_held(string file)
    {
        var (sink, runner) = Run(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file)));

        var held = new HashSet<(KeyIndex, MouseButtons)>();
        foreach (var a in sink.All)
        {
            switch (a.Kind)
            {
                case InputActionKind.KeyDown or InputActionKind.ButtonDown:
                    Assert.True(held.Add((a.Key, a.Button)), $"{a} while already held");
                    break;
                case InputActionKind.KeyUp or InputActionKind.ButtonUp:
                    Assert.True(held.Remove((a.Key, a.Button)), $"{a} while not held");
                    break;
            }
        }

        Assert.Empty(held);
        Assert.Equal(0, runner.Stats.PacketsRejected);
    }

    [Fact]
    public void Silence_longer_than_500_ms_releases_and_resuming_presses_again()
    {
        var (sink, runner) = Run("down KeyW\nwait 50\nsilence 800\nwait 50\nup KeyW");
        var w = new KeyIndex(0x11);
        Assert.Equal(
            [InputAction.KeyDown(w), InputAction.KeyUp(w), InputAction.KeyDown(w), InputAction.KeyUp(w)],
            sink.All.Where(a => a.Key == w));
        Assert.Equal(1, runner.Stats.Timeouts);
    }

    [Fact]
    public void Tap_survives_one_lost_packet()
    {
        var (sink, runner) = Run("lose 1\ntap KeyE 40");
        Assert.Equal(1, runner.Stats.PacketsLost);
        Assert.Contains(InputAction.KeyDown(new KeyIndex(0x12)), sink.All);
    }

    [Fact]
    public void Slow_move_delivers_the_exact_total()
    {
        var (sink, _) = Run("move 333 -101 500");
        var moves = sink.All.Where(a => a.Kind == InputActionKind.Move).ToList();
        Assert.True(moves.Count > 50);
        Assert.Equal(333, moves.Sum(m => m.X));
        Assert.Equal(-101, moves.Sum(m => m.Y));
    }
}
