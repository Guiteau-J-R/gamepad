using GamePad.Core.Protocol;

namespace GamePad.Input;

public enum InputActionKind : byte
{
    KeyDown,
    KeyUp,
    ButtonDown,
    ButtonUp,
    Move,
    Scroll,
    HScroll,
}

/// <summary>One input to inject. Each action maps to exactly one Windows <c>INPUT</c>.</summary>
/// <param name="Kind">What to inject.</param>
/// <param name="Key">Key, for <see cref="InputActionKind.KeyDown"/>/<see cref="InputActionKind.KeyUp"/>.</param>
/// <param name="Button">Single mouse button, for <see cref="InputActionKind.ButtonDown"/>/<see cref="InputActionKind.ButtonUp"/>.</param>
/// <param name="X">Move: dx in pixels. Scroll/HScroll: delta in 1/120 notch units.</param>
/// <param name="Y">Move: dy in pixels.</param>
public readonly record struct InputAction(
    InputActionKind Kind,
    KeyIndex Key = default,
    MouseButtons Button = MouseButtons.None,
    int X = 0,
    int Y = 0)
{
    public static InputAction KeyDown(KeyIndex key) => new(InputActionKind.KeyDown, Key: key);

    public static InputAction KeyUp(KeyIndex key) => new(InputActionKind.KeyUp, Key: key);

    public static InputAction ButtonDown(MouseButtons button) => new(InputActionKind.ButtonDown, Button: button);

    public static InputAction ButtonUp(MouseButtons button) => new(InputActionKind.ButtonUp, Button: button);

    public static InputAction Move(int dx, int dy) => new(InputActionKind.Move, X: dx, Y: dy);

    public static InputAction Scroll(int delta) => new(InputActionKind.Scroll, X: delta);

    public static InputAction HScroll(int delta) => new(InputActionKind.HScroll, X: delta);

    public override string ToString() => Kind switch
    {
        InputActionKind.KeyDown or InputActionKind.KeyUp => $"{Kind} {Key}",
        InputActionKind.ButtonDown or InputActionKind.ButtonUp => $"{Kind} {Button}",
        InputActionKind.Move => $"Move {X},{Y}",
        _ => $"{Kind} {X}",
    };
}
