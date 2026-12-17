using GamePad.Core.Protocol;
using GamePad.Replay;

namespace GamePad.Tests.Replay;

public class ReplayScriptTests
{
    private static readonly KeyNames Keys = KeyNames.LoadDefault();

    [Fact]
    public void Parses_every_command()
    {
        var commands = ReplayScript.Parse(
            """
            # comment
            wait 100
            down KeyW      # trailing comment
            up keyw
            tap Mouse4 30
            type "Hi # not a comment\n"
            move -5 10 80
            scroll -2 1
            lose 3
            silence 600
            release
            echo hello there
            """,
            Keys);

        Assert.Collection(
            commands,
            c => Assert.Equal(new WaitCommand(2, 100), c),
            c => Assert.Equal(new PressCommand(3, ScriptInput.ForKey(new KeyIndex(0x11)), true), c),
            c => Assert.Equal(new PressCommand(4, ScriptInput.ForKey(new KeyIndex(0x11)), false), c),
            c => Assert.Equal(new TapCommand(5, ScriptInput.ForButton(MouseButtons.X1), 30), c),
            c => Assert.Equal(new TypeCommand(6, "Hi # not a comment\n"), c),
            c => Assert.Equal(new MoveCommand(7, -5, 10, 80), c),
            c => Assert.Equal(new ScrollCommand(8, -2, 1), c),
            c => Assert.Equal(new LoseCommand(9, 3), c),
            c => Assert.Equal(new SilenceCommand(10, 600), c),
            c => Assert.Equal(new ReleaseCommand(11), c),
            c => Assert.Equal(new EchoCommand(12, "hello there"), c));
    }

    [Theory]
    [InlineData("jump 3", 1, "unknown command")]
    [InlineData("\n\ndown KeyNope", 3, "unknown key")]
    [InlineData("wait", 1, "missing argument")]
    [InlineData("wait -1", 1, "at least 0")]
    [InlineData("move 1 x", 1, "not a number")]
    [InlineData("type hello", 1, "quoted")]
    public void Errors_report_the_line(string script, int line, string message)
    {
        var e = Assert.Throws<ScriptException>(() => ReplayScript.Parse(script, Keys));
        Assert.Equal(line, e.Line);
        Assert.Contains(message, e.Message, StringComparison.Ordinal);
    }
}
