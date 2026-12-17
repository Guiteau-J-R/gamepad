using System.Buffers.Binary;

namespace GamePad.Core.Protocol;

/// <summary>PING / PONG packet (PROTOCOL.md §2.1): header ‖ 8-byte payload ‖ tag, 34 bytes.</summary>
public readonly record struct ProbePacket(PacketType Type, uint Session, uint Id, ulong Payload)
{
    public const int Size = ProtocolConstants.HeaderSize + 8 + ProtocolConstants.TagSize; // 34

    /// <summary>Writes the plaintext layout (tag zeroed) into <paramref name="destination"/>.</summary>
    public void Write(Span<byte> destination)
    {
        if (Type is not (PacketType.Ping or PacketType.Pong))
        {
            throw new InvalidOperationException($"Not a probe type: {Type}");
        }

        var b = destination[..Size];
        b.Clear();
        b[0] = ProtocolConstants.Version;
        b[1] = (byte)Type;
        BinaryPrimitives.WriteUInt32LittleEndian(b[2..], Session);
        BinaryPrimitives.WriteUInt32LittleEndian(b[6..], Id);
        BinaryPrimitives.WriteUInt64LittleEndian(b[10..], Payload);
    }

    /// <summary>Reads a plaintext (already decrypted) probe.</summary>
    public static bool TryRead(ReadOnlySpan<byte> source, out ProbePacket packet)
    {
        packet = default;
        if (source.Length != Size || !PacketCrypto.TryReadHeader(source, out var type, out var session, out var id)
            || type is not (PacketType.Ping or PacketType.Pong))
        {
            return false;
        }

        packet = new ProbePacket(type, session, id, BinaryPrimitives.ReadUInt64LittleEndian(source[10..]));
        return true;
    }
}
