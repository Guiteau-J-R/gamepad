using System.Text.Json;
using GamePad.Core.Protocol;

namespace GamePad.Replay;

/// <summary>Resolves key names from protocol/keys.json (W3C codes, e.g. KeyW) and mouse button names.</summary>
public sealed class KeyNames
{
    private static readonly Dictionary<string, MouseButtons> ButtonNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Mouse1"] = MouseButtons.Left, ["MouseLeft"] = MouseButtons.Left,
        ["Mouse2"] = MouseButtons.Right, ["MouseRight"] = MouseButtons.Right,
        ["Mouse3"] = MouseButtons.Middle, ["MouseMiddle"] = MouseButtons.Middle,
        ["Mouse4"] = MouseButtons.X1, ["MouseX1"] = MouseButtons.X1,
        ["Mouse5"] = MouseButtons.X2, ["MouseX2"] = MouseButtons.X2,
    };

    private readonly Dictionary<string, KeyIndex> _keys;

    public KeyNames(IReadOnlyDictionary<string, byte> keys) =>
        _keys = keys.ToDictionary(k => k.Key, k => new KeyIndex(k.Value), StringComparer.OrdinalIgnoreCase);

    public static KeyNames Load(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var map = doc.RootElement.GetProperty("keys").EnumerateArray()
            .ToDictionary(k => k.GetProperty("code").GetString()!, k => k.GetProperty("index").GetByte());
        return new KeyNames(map);
    }

    public static KeyNames LoadDefault() => Load(Path.Combine(AppContext.BaseDirectory, "keys.json"));

    public bool TryResolve(string name, out ScriptInput input)
    {
        if (ButtonNames.TryGetValue(name, out var button))
        {
            input = ScriptInput.ForButton(button);
            return true;
        }

        if (_keys.TryGetValue(name, out var key))
        {
            input = ScriptInput.ForKey(key);
            return true;
        }

        input = default;
        return false;
    }

    public KeyIndex Key(string code) =>
        _keys.TryGetValue(code, out var k) ? k : throw new KeyNotFoundException($"Unknown key code '{code}'");
}

/// <summary>A key or a mouse button named in a script.</summary>
public readonly record struct ScriptInput(KeyIndex? Key, MouseButtons Button)
{
    public static ScriptInput ForKey(KeyIndex key) => new(key, MouseButtons.None);

    public static ScriptInput ForButton(MouseButtons button) => new(null, button);
}
