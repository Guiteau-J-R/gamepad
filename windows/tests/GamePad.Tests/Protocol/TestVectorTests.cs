using System.Text.Json;
using GamePad.Core.Protocol;

namespace GamePad.Tests.Protocol;

/// <summary>Checks the codec against protocol/test-vectors.json, shared with the Android implementation.</summary>
public class TestVectorTests
{
    public static TheoryData<string> VectorNames()
    {
        var data = new TheoryData<string>();
        foreach (var v in LoadVectors())
        {
            data.Add(v.GetProperty("name").GetString()!);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(VectorNames))]
    public void Encode_matches_vector(string name)
    {
        var (packet, hex) = Load(name);
        Assert.Equal(hex, Convert.ToHexStringLower(StatePacketCodec.Encode(packet)));
    }

    [Theory]
    [MemberData(nameof(VectorNames))]
    public void Decode_matches_vector(string name)
    {
        var (expected, hex) = Load(name);
        Assert.True(StatePacketCodec.TryRead(Convert.FromHexString(hex), out var actual));
        Assert.Equal(expected, actual);
    }

    private static (StatePacket Packet, string Hex) Load(string name)
    {
        var v = LoadVectors().Single(x => x.GetProperty("name").GetString() == name);
        var keys = v.GetProperty("keys").EnumerateArray().Select(k => k.GetByte()).ToArray();
        var state = new InputState(
            KeyBitmap.Of(keys),
            (MouseButtons)v.GetProperty("buttons").GetByte(),
            v.GetProperty("move_x").GetInt32(),
            v.GetProperty("move_y").GetInt32(),
            v.GetProperty("scroll_v").GetInt32(),
            v.GetProperty("scroll_h").GetInt32());
        var packet = new StatePacket(v.GetProperty("session").GetUInt32(), v.GetProperty("seq").GetUInt32(), state);
        return (packet, v.GetProperty("hex").GetString()!);
    }

    private static JsonElement[] LoadVectors()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "test-vectors.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("vectors").EnumerateArray().Select(e => e.Clone()).ToArray();
    }
}
