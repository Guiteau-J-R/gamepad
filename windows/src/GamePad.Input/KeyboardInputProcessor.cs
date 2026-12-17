using GamePad.Core.Protocol;

namespace GamePad.Input;

/// <summary>
/// Turns the difference between two key bitmaps into key actions (PROTOCOL.md §2.5).
/// Modifiers are pressed before the other keys and released after them, so a combination such as
/// Shift+A or Ctrl+C that arrives in a single packet reaches applications in the right order.
/// </summary>
public static class KeyboardInputProcessor
{
    /// <summary>Ctrl, Shift, Alt and Windows keys, left and right.</summary>
    public static bool IsModifier(KeyIndex key) => key.Value is
        0x1D or 0x9D or // Ctrl
        0x2A or 0x36 or // Shift
        0x38 or 0xB8 or // Alt, AltGr
        0xDB or 0xDC;   // Windows

    public static void AppendReleases(KeyBitmap previous, KeyBitmap next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var released = previous.Except(next);
        Append(released, modifiers: false, InputAction.KeyUp, output);
        Append(released, modifiers: true, InputAction.KeyUp, output);
    }

    public static void AppendPresses(KeyBitmap previous, KeyBitmap next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var pressed = next.Except(previous);
        Append(pressed, modifiers: true, InputAction.KeyDown, output);
        Append(pressed, modifiers: false, InputAction.KeyDown, output);
    }

    private static void Append(KeyBitmap keys, bool modifiers, Func<KeyIndex, InputAction> action, List<InputAction> output)
    {
        foreach (var key in keys.Keys())
        {
            if (IsModifier(key) == modifiers)
            {
                output.Add(action(key));
            }
        }
    }
}
