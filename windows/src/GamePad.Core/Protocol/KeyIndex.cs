namespace GamePad.Core.Protocol;

/// <summary>
/// A key index: the Windows set-1 scan code, with the E0 "extended" flag folded into bit 7.
/// </summary>
public readonly record struct KeyIndex(byte Value)
{
    public ushort ScanCode => (ushort)(Value & 0x7F);

    public bool IsExtended => (Value & 0x80) != 0;

    public static KeyIndex FromScanCode(ushort scanCode, bool extended)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(scanCode, (ushort)0x7F);
        return new KeyIndex((byte)(scanCode | (extended ? 0x80 : 0)));
    }

    public override string ToString() => $"0x{Value:X2}";
}
