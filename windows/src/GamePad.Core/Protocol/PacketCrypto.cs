using System.Buffers.Binary;
using System.Security.Cryptography;

namespace GamePad.Core.Protocol;

/// <summary>
/// ChaCha20-Poly1305 protection of UDP packets (PROTOCOL.md §2.3): header in clear as associated data,
/// payload encrypted in place, 16-byte tag at the end. Thread-safe for concurrent use.
/// </summary>
public sealed class PacketCrypto : IDisposable
{
    public const int KeySize = 32;
    public const int NonceSize = 12;

    private readonly ChaCha20Poly1305 _aead;

    public PacketCrypto(ReadOnlySpan<byte> key)
    {
        if (key.Length != KeySize)
        {
            throw new ArgumentException($"Key must be {KeySize} bytes", nameof(key));
        }

        _aead = new ChaCha20Poly1305(key);
    }

    public static byte[] NewKey() => RandomNumberGenerator.GetBytes(KeySize);

    /// <summary>Encrypts <paramref name="packet"/> (header ‖ plaintext payload ‖ tag space) in place.</summary>
    public void Seal(Span<byte> packet)
    {
        var payload = Payload(packet);
        Span<byte> nonce = stackalloc byte[NonceSize];
        WriteNonce(packet, nonce);
        _aead.Encrypt(nonce, payload, payload, packet[^ProtocolConstants.TagSize..], packet[..ProtocolConstants.HeaderSize]);
    }

    /// <summary>Verifies the tag and decrypts the payload in place. Returns false if the packet is not authentic.</summary>
    public bool TryOpen(Span<byte> packet)
    {
        if (packet.Length < ProtocolConstants.HeaderSize + ProtocolConstants.TagSize)
        {
            return false;
        }

        var payload = Payload(packet);
        Span<byte> nonce = stackalloc byte[NonceSize];
        WriteNonce(packet, nonce);
        try
        {
            _aead.Decrypt(nonce, payload, packet[^ProtocolConstants.TagSize..], payload, packet[..ProtocolConstants.HeaderSize]);
            return true;
        }
        catch (AuthenticationTagMismatchException)
        {
            return false;
        }
    }

    public void Dispose() => _aead.Dispose();

    /// <summary>Nonce = session (u32 LE) ‖ type (u8) ‖ 00 00 00 ‖ seq (u32 LE).</summary>
    internal static void WriteNonce(ReadOnlySpan<byte> header, Span<byte> nonce)
    {
        nonce.Clear();
        header.Slice(2, 4).CopyTo(nonce);          // session
        nonce[4] = header[1];                       // type
        header.Slice(6, 4).CopyTo(nonce[8..]);      // seq
    }

    private static Span<byte> Payload(Span<byte> packet)
    {
        var payloadLength = packet.Length - ProtocolConstants.HeaderSize - ProtocolConstants.TagSize;
        ArgumentOutOfRangeException.ThrowIfNegative(payloadLength, nameof(packet));
        return packet.Slice(ProtocolConstants.HeaderSize, payloadLength);
    }

    /// <summary>Reads the header fields common to every packet type.</summary>
    public static bool TryReadHeader(ReadOnlySpan<byte> packet, out PacketType type, out uint session, out uint seq)
    {
        type = default;
        session = seq = 0;
        if (packet.Length < ProtocolConstants.HeaderSize || packet[0] != ProtocolConstants.Version)
        {
            return false;
        }

        type = (PacketType)packet[1];
        session = BinaryPrimitives.ReadUInt32LittleEndian(packet[2..]);
        seq = BinaryPrimitives.ReadUInt32LittleEndian(packet[6..]);
        return true;
    }
}
