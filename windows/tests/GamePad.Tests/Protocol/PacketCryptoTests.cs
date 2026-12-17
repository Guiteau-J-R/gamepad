using GamePad.Core.Protocol;

namespace GamePad.Tests.Protocol;

public class PacketCryptoTests
{
    private static readonly byte[] Key = VectorFile.Get("encryption").Hex("key");

    public static TheoryData<string> StateVectors()
    {
        var data = new TheoryData<string>();
        foreach (var v in VectorFile.Get("vectors").EnumerateArray())
        {
            data.Add(v.GetProperty("name").GetString()!);
        }
        return data;
    }

    private static byte[] Plain(string name) =>
        VectorFile.Get("vectors").EnumerateArray().Single(v => v.GetProperty("name").GetString() == name).Hex("hex");

    private static byte[] Encrypted(string name) =>
        VectorFile.Get("encrypted").EnumerateArray().Single(v => v.GetProperty("name").GetString() == name).Hex("hex");

    [Theory]
    [MemberData(nameof(StateVectors))]
    public void Seal_matches_encrypted_state_vector(string name)
    {
        using var crypto = new PacketCrypto(Key);
        var packet = Plain(name);
        crypto.Seal(packet);
        Assert.Equal(Encrypted(name), packet);
    }

    [Theory]
    [MemberData(nameof(StateVectors))]
    public void Open_recovers_the_plaintext_layout(string name)
    {
        using var crypto = new PacketCrypto(Key);
        var packet = Encrypted(name);
        Assert.True(crypto.TryOpen(packet));
        var plain = Plain(name);
        Assert.Equal(plain[..^16], packet[..^16]); // tag differs: zero in the plaintext vector
    }

    [Theory]
    [InlineData("ping_1", PacketType.Ping)]
    [InlineData("pong_1", PacketType.Pong)]
    public void Probe_vectors_round_trip(string name, PacketType type)
    {
        using var crypto = new PacketCrypto(Key);
        var probe = new ProbePacket(type, 305419896, 1, 0x7766554433221100);
        var packet = new byte[ProbePacket.Size];
        probe.Write(packet);
        crypto.Seal(packet);
        Assert.Equal(Encrypted(name), packet);

        Assert.True(crypto.TryOpen(packet));
        Assert.True(ProbePacket.TryRead(packet, out var decoded));
        Assert.Equal(probe, decoded);
    }

    [Theory]
    [InlineData(0)]   // header (associated data)
    [InlineData(20)]  // payload
    [InlineData(74)]  // tag
    public void Any_modified_byte_fails_authentication(int offset)
    {
        using var crypto = new PacketCrypto(Key);
        var packet = Encrypted("w_shift_up_left_click_moving");
        packet[offset] ^= 0x01;
        Assert.False(crypto.TryOpen(packet));
    }

    [Fact]
    public void Wrong_key_fails_authentication()
    {
        using var crypto = new PacketCrypto(PacketCrypto.NewKey());
        Assert.False(crypto.TryOpen(Encrypted("idle_empty_state")));
    }

    [Fact]
    public void Ping_and_pong_with_same_id_use_different_nonces()
    {
        var ping = Encrypted("ping_1");
        var pong = Encrypted("pong_1");
        Assert.NotEqual(ping[10..18], pong[10..18]); // same plaintext, different keystream
    }
}
