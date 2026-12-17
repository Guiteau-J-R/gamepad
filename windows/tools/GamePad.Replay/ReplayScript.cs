using System.Globalization;

namespace GamePad.Replay;

public abstract record ScriptCommand(int Line);

public sealed record WaitCommand(int Line, int Milliseconds) : ScriptCommand(Line);

public sealed record PressCommand(int Line, ScriptInput Input, bool Down) : ScriptCommand(Line);

public sealed record TapCommand(int Line, ScriptInput Input, int Milliseconds) : ScriptCommand(Line);

public sealed record TypeCommand(int Line, string Text) : ScriptCommand(Line);

public sealed record MoveCommand(int Line, int Dx, int Dy, int Milliseconds) : ScriptCommand(Line);

public sealed record ScrollCommand(int Line, int Vertical, int Horizontal) : ScriptCommand(Line);

public sealed record LoseCommand(int Line, int Packets) : ScriptCommand(Line);

public sealed record SilenceCommand(int Line, int Milliseconds) : ScriptCommand(Line);

public sealed record ReleaseCommand(int Line) : ScriptCommand(Line);

public sealed record EchoCommand(int Line, string Text) : ScriptCommand(Line);

public sealed class ScriptException(int line, string message) : Exception($"line {line}: {message}")
{
    public int Line { get; } = line;
}

/// <summary>
/// Parser for replay scripts (*.gpr). One command per line; '#' starts a comment.
/// <code>
/// wait 500              keep sending the current state for 500 ms
/// down KeyW | up KeyW   press / release a key (codes from keys.json) or Mouse1..Mouse5
/// tap KeyE [ms]         press, hold ms (default 50), release
/// type "hello"          tap the keys for the text (US QWERTY positions)
/// move dx dy [ms]       move the cursor, spread over ms (default: one packet)
/// scroll v [h]          scroll v notches (+up) and h notches (+right)
/// lose n                the next n packets are lost on the network
/// silence ms            the phone stops sending for ms (tests the 500 ms release)
/// release               the phone releases everything
/// echo text             print a message
/// </code>
/// </summary>
public static class ReplayScript
{
    public static IReadOnlyList<ScriptCommand> Parse(string text, KeyNames keys)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(keys);
        var commands = new List<ScriptCommand>();
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var lineNo = i + 1;
            var line = StripComment(lines[i]).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var space = line.IndexOf(' ', StringComparison.Ordinal);
            var verb = (space < 0 ? line : line[..space]).ToLowerInvariant();
            var rest = space < 0 ? string.Empty : line[(space + 1)..].Trim();
            var args = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            commands.Add(verb switch
            {
                "wait" => new WaitCommand(lineNo, Int(args, 0, lineNo, min: 0)),
                "down" => new PressCommand(lineNo, Input(args, lineNo, keys), Down: true),
                "up" => new PressCommand(lineNo, Input(args, lineNo, keys), Down: false),
                "tap" => new TapCommand(lineNo, Input(args, lineNo, keys), OptionalInt(args, 1, 50, lineNo)),
                "type" => new TypeCommand(lineNo, Quoted(rest, lineNo)),
                "move" => new MoveCommand(lineNo, Int(args, 0, lineNo), Int(args, 1, lineNo), OptionalInt(args, 2, 0, lineNo)),
                "scroll" => new ScrollCommand(lineNo, Int(args, 0, lineNo), OptionalInt(args, 1, 0, lineNo, min: int.MinValue)),
                "lose" => new LoseCommand(lineNo, Int(args, 0, lineNo, min: 1)),
                "silence" => new SilenceCommand(lineNo, Int(args, 0, lineNo, min: 1)),
                "release" => new ReleaseCommand(lineNo),
                "echo" => new EchoCommand(lineNo, rest),
                _ => throw new ScriptException(lineNo, $"unknown command '{verb}'"),
            });
        }

        return commands;
    }

    private static string StripComment(string line)
    {
        var inQuotes = false;
        for (var i = 0; i < line.Length; i++)
        {
            if (line[i] == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (line[i] == '#' && !inQuotes)
            {
                return line[..i];
            }
        }

        return line;
    }

    private static ScriptInput Input(string[] args, int line, KeyNames keys)
    {
        if (args.Length == 0)
        {
            throw new ScriptException(line, "missing key or button name");
        }

        return keys.TryResolve(args[0], out var input)
            ? input
            : throw new ScriptException(line, $"unknown key or button '{args[0]}'");
    }

    private static int Int(string[] args, int index, int line, int min = int.MinValue)
    {
        if (index >= args.Length)
        {
            throw new ScriptException(line, $"missing argument {index + 1}");
        }

        if (!int.TryParse(args[index], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
        {
            throw new ScriptException(line, $"'{args[index]}' is not a number");
        }

        return value >= min ? value : throw new ScriptException(line, $"argument {index + 1} must be at least {min}");
    }

    private static int OptionalInt(string[] args, int index, int fallback, int line, int min = 0) =>
        index < args.Length ? Int(args, index, line, min) : fallback;

    private static string Quoted(string rest, int line)
    {
        if (rest.Length < 2 || rest[0] != '"' || rest[^1] != '"')
        {
            throw new ScriptException(line, "type expects a quoted string");
        }

        return rest[1..^1].Replace("\\n", "\n", StringComparison.Ordinal);
    }
}
