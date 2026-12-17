using GamePad.Core.Protocol;

namespace GamePad.Input;

/// <summary>Turns a change of the held-key bitmap into key releases and presses.</summary>
public static class KeyboardInputProcessor
{
    public static void AppendReleases(KeyBitmap previous, KeyBitmap next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (var key in previous.Except(next).Keys())
        {
            output.Add(InputAction.KeyUp(key));
        }
    }

    public static void AppendPresses(KeyBitmap previous, KeyBitmap next, List<InputAction> output)
    {
        ArgumentNullException.ThrowIfNull(output);
        foreach (var key in next.Except(previous).Keys())
        {
            output.Add(InputAction.KeyDown(key));
        }
    }
}
