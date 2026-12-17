using GamePad.Core.Protocol;

namespace GamePad.Input;

/// <summary>Turns changes of mouse buttons and cumulative counters into mouse actions.</summary>
public static class MouseInputProcessor
{
    private static readonly MouseButtons[] AllButtons =
        [MouseButtons.Left, MouseButtons.Right, MouseButtons.Middle, MouseButtons.X1, MouseButtons.X2];

    /// <summary>Movement and scrolling since <paramref name="previous"/>, using wrapping i32 deltas.</summary>
    public static void AppendMotion(in InputState previous, in InputState next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        var dx = InputState.CounterDelta(previous.MoveX, next.MoveX);
        var dy = InputState.CounterDelta(previous.MoveY, next.MoveY);
        if (dx != 0 || dy != 0)
        {
            output.Add(InputAction.Move(dx, dy));
        }

        var dv = InputState.CounterDelta(previous.ScrollV, next.ScrollV);
        if (dv != 0)
        {
            output.Add(InputAction.Scroll(dv));
        }

        var dh = InputState.CounterDelta(previous.ScrollH, next.ScrollH);
        if (dh != 0)
        {
            output.Add(InputAction.HScroll(dh));
        }
    }

    public static void AppendReleases(MouseButtons previous, MouseButtons next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (var b in AllButtons)
        {
            if ((previous & ~next & b) != 0)
            {
                output.Add(InputAction.ButtonUp(b));
            }
        }
    }

    public static void AppendPresses(MouseButtons previous, MouseButtons next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (var b in AllButtons)
        {
            if ((next & ~previous & b) != 0)
            {
                output.Add(InputAction.ButtonDown(b));
            }
        }
    }
}
