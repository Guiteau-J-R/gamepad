using System.Buffers.Binary;

namespace GamePad.Core.Protocol;

/// <summary>
/// Binary layout of the v1 state packet (75 bytes, little-endian). This class handles the plaintext
/// layout only; payload encryption and the tag are applied on top of it (Phase 2).
/// </summary>
public static class StatePacketCodec
{
    private const int SessionOffset = 2;
    private const int SequenceOffset = 6;
    private const int KeysOffset = ProtocolConstants.HeaderSize;
    private const int ButtonsOffset = KeysOffset + ProtocolConstants.KeyBitmapBytes; // 42
    private const int MoveXOffset = ButtonsOffset + 1;                                // 43
    private const int MoveYOffset = MoveXOffset + 4;
    private const int ScrollVOffset = MoveYOffset + 4;
    private const int ScrollHOffset = ScrollVOffset + 4;

    /// <summary>Writes the packet into <paramref name="destination"/>; the tag bytes are zeroed.</summary>
    public static void Write(in StatePacket packet, Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, ProtocolConstants.PacketSize);
        var buffer = destination[..ProtocolConstants.PacketSize];
        buffer.Clear();

        var state = packet.State;
        buffer[0] = ProtocolConstants.Version;
        buffer[1] = ProtocolConstants.TypeState;
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[SessionOffset..], packet.Session);
        BinaryPrimitives.WriteUInt32LittleEndian(buffer[SequenceOffset..], packet.Sequence);
        state.Keys.Write(buffer[KeysOffset..]);
        buffer[ButtonsOffset] = (byte)(state.Buttons & MouseButtons.All);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[MoveXOffset..], state.MoveX);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[MoveYOffset..], state.MoveY);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[ScrollVOffset..], state.ScrollV);
        BinaryPrimitives.WriteInt32LittleEndian(buffer[ScrollHOffset..], state.ScrollH);
    }

    public static byte[] Encode(in StatePacket packet)
    {
        var bytes = new byte[ProtocolConstants.PacketSize];
        Write(packet, bytes);
        return bytes;
    }

    /// <summary>
    /// Reads a plaintext packet. Returns false for a wrong length, unknown version or type,
    /// or reserved button bits set. Does not check the tag.
    /// </summary>
    public static bool TryRead(ReadOnlySpan<byte> source, out StatePacket packet)
    {
        packet = default;
        if (source.Length != ProtocolConstants.PacketSize
            || source[0] != ProtocolConstants.Version
            || source[1] != ProtocolConstants.TypeState)
        {
            return false;
        }

        var buttons = (MouseButtons)source[ButtonsOffset];
        if ((buttons & ~MouseButtons.All) != 0)
        {
            return false;
        }

        var state = new InputState(
            KeyBitmap.Read(source[KeysOffset..]),
            buttons,
            BinaryPrimitives.ReadInt32LittleEndian(source[MoveXOffset..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[MoveYOffset..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[ScrollVOffset..]),
            BinaryPrimitives.ReadInt32LittleEndian(source[ScrollHOffset..]));

        packet = new StatePacket(
            BinaryPrimitives.ReadUInt32LittleEndian(source[SessionOffset..]),
            BinaryPrimitives.ReadUInt32LittleEndian(source[SequenceOffset..]),
            state);
        return true;
    }
}
