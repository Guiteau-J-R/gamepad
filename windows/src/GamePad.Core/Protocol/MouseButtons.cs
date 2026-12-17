namespace GamePad.Core.Protocol;

/// <summary>Held mouse buttons, as carried in the <c>buttons</c> byte of a state packet.</summary>
[Flags]
public enum MouseButtons : byte
{
    None = 0,
    Left = 1 << 0,
    Right = 1 << 1,
    Middle = 1 << 2,
    X1 = 1 << 3,
    X2 = 1 << 4,
    All = Left | Right | Middle | X1 | X2,
}
