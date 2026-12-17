using System.Buffers.Binary;
using System.Numerics;

namespace GamePad.Core.Protocol;

/// <summary>Immutable set of held keys: 256 bits, bit i = key index i.</summary>
public readonly struct KeyBitmap : IEquatable<KeyBitmap>
{
    private readonly ulong _w0, _w1, _w2, _w3;

    private KeyBitmap(ulong w0, ulong w1, ulong w2, ulong w3) => (_w0, _w1, _w2, _w3) = (w0, w1, w2, w3);

    public static KeyBitmap Empty => default;

    public bool IsEmpty => (_w0 | _w1 | _w2 | _w3) == 0;

    public int Count =>
        BitOperations.PopCount(_w0) + BitOperations.PopCount(_w1) +
        BitOperations.PopCount(_w2) + BitOperations.PopCount(_w3);

    public static KeyBitmap Of(params ReadOnlySpan<byte> indices)
    {
        var result = Empty;
        foreach (var i in indices)
        {
            result = result.With(new KeyIndex(i));
        }
        return result;
    }

    public bool Contains(KeyIndex key) => (Word(key.Value >> 6) & (1UL << (key.Value & 63))) != 0;

    public KeyBitmap With(KeyIndex key) => Combine(key, set: true);

    public KeyBitmap Without(KeyIndex key) => Combine(key, set: false);

    /// <summary>Keys in this set that are not in <paramref name="other"/>.</summary>
    public KeyBitmap Except(KeyBitmap other) =>
        new(_w0 & ~other._w0, _w1 & ~other._w1, _w2 & ~other._w2, _w3 & ~other._w3);

    public IEnumerable<KeyIndex> Keys()
    {
        for (var w = 0; w < 4; w++)
        {
            var bits = Word(w);
            while (bits != 0)
            {
                var bit = BitOperations.TrailingZeroCount(bits);
                yield return new KeyIndex((byte)((w << 6) | bit));
                bits &= bits - 1;
            }
        }
    }

    /// <summary>Reads the 32-byte wire form (bit i = bit i&amp;7 of byte i&gt;&gt;3).</summary>
    public static KeyBitmap Read(ReadOnlySpan<byte> source)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(source.Length, ProtocolConstants.KeyBitmapBytes);
        return new KeyBitmap(
            BinaryPrimitives.ReadUInt64LittleEndian(source),
            BinaryPrimitives.ReadUInt64LittleEndian(source[8..]),
            BinaryPrimitives.ReadUInt64LittleEndian(source[16..]),
            BinaryPrimitives.ReadUInt64LittleEndian(source[24..]));
    }

    public void Write(Span<byte> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, ProtocolConstants.KeyBitmapBytes);
        BinaryPrimitives.WriteUInt64LittleEndian(destination, _w0);
        BinaryPrimitives.WriteUInt64LittleEndian(destination[8..], _w1);
        BinaryPrimitives.WriteUInt64LittleEndian(destination[16..], _w2);
        BinaryPrimitives.WriteUInt64LittleEndian(destination[24..], _w3);
    }

    public bool Equals(KeyBitmap other) =>
        _w0 == other._w0 && _w1 == other._w1 && _w2 == other._w2 && _w3 == other._w3;

    public override bool Equals(object? obj) => obj is KeyBitmap other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_w0, _w1, _w2, _w3);

    public static bool operator ==(KeyBitmap left, KeyBitmap right) => left.Equals(right);

    public static bool operator !=(KeyBitmap left, KeyBitmap right) => !left.Equals(right);

    public override string ToString() => $"[{string.Join(", ", Keys())}]";

    private ulong Word(int w) => w switch { 0 => _w0, 1 => _w1, 2 => _w2, _ => _w3 };

    private KeyBitmap Combine(KeyIndex key, bool set)
    {
        var mask = 1UL << (key.Value & 63);
        ulong Apply(ulong word) => set ? word | mask : word & ~mask;
        return (key.Value >> 6) switch
        {
            0 => new KeyBitmap(Apply(_w0), _w1, _w2, _w3),
            1 => new KeyBitmap(_w0, Apply(_w1), _w2, _w3),
            2 => new KeyBitmap(_w0, _w1, Apply(_w2), _w3),
            _ => new KeyBitmap(_w0, _w1, _w2, Apply(_w3)),
        };
    }
}
