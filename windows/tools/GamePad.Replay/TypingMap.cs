namespace GamePad.Replay;

/// <summary>Characters → key codes for the <c>type</c> command, by US QWERTY key position.</summary>
public static class TypingMap
{
    private static readonly Dictionary<char, (string Code, bool Shift)> Symbols = new()
    {
        [' '] = ("Space", false), ['\n'] = ("Enter", false), ['\t'] = ("Tab", false),
        ['.'] = ("Period", false), [','] = ("Comma", false), ['-'] = ("Minus", false),
        ['='] = ("Equal", false), [';'] = ("Semicolon", false), ['\''] = ("Quote", false),
        ['/'] = ("Slash", false), ['!'] = ("Digit1", true), ['?'] = ("Slash", true),
        [':'] = ("Semicolon", true), ['_'] = ("Minus", true),
    };

    public static (string Code, bool Shift) Map(char c) => c switch
    {
        >= 'a' and <= 'z' => ($"Key{char.ToUpperInvariant(c)}", false),
        >= 'A' and <= 'Z' => ($"Key{c}", true),
        >= '0' and <= '9' => ($"Digit{c}", false),
        _ when Symbols.TryGetValue(c, out var s) => s,
        _ => throw new ArgumentOutOfRangeException(nameof(c), c, "Character not supported by type"),
    };
}
