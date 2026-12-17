namespace GamePad.Core.Protocol;

/// <summary>The complete input state carried by one state packet.</summary>
/// <param name="Keys">Held keys.</param>
/// <param name="Buttons">Held mouse buttons.</param>
/// <param name="MoveX">Cumulative cursor movement, X (wraps as i32).</param>
/// <param name="MoveY">Cumulative cursor movement, Y (wraps as i32).</param>
/// <param name="ScrollV">Cumulative vertical scroll, 1/120 notch units (wraps as i32).</param>
/// <param name="ScrollH">Cumulative horizontal scroll, 1/120 notch units (wraps as i32).</param>
public readonly record struct InputState(
    KeyBitmap Keys,
    MouseButtons Buttons,
    int MoveX,
    int MoveY,
    int ScrollV,
    int ScrollH)
{
    public static InputState Empty => default;

    /// <summary>Difference between two cumulative counters, with i32 wrap-around.</summary>
    public static int CounterDelta(int previous, int current) => unchecked(current - previous);
}
