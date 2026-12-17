namespace GamePad.Core.Protocol;

/// <summary>Constants of protocol v1. See protocol/PROTOCOL.md.</summary>
public static class ProtocolConstants
{
    public const byte Version = 1;
    public const byte TypeState = 1;

    public const int ControlPort = 47800;
    public const int InputPort = 47801;

    public const int HeaderSize = 10;
    public const int PayloadSize = 49;
    public const int TagSize = 16;
    public const int PacketSize = HeaderSize + PayloadSize + TagSize; // 75

    public const int KeyBitmapBytes = 32;

    /// <summary>Release all inputs when no valid packet has arrived for this long.</summary>
    public static readonly TimeSpan InputTimeout = TimeSpan.FromMilliseconds(500);
}
