using GamePad.Core.Protocol;

namespace GamePad.Tests.Protocol;

public class StatePacketCodecTests
{
    private static readonly StatePacket Sample = new(
        7, 1000, new InputState(KeyBitmap.Of(0x11, 0xC8), MouseButtons.Left | MouseButtons.X2, 10, -20, 120, 0));

    [Fact]
    public void Packet_is_75_bytes()
    {
        Assert.Equal(75, ProtocolConstants.PacketSize);
        Assert.Equal(75, StatePacketCodec.Encode(Sample).Length);
    }

    [Fact]
    public void Round_trip_preserves_packet()
    {
        Assert.True(StatePacketCodec.TryRead(StatePacketCodec.Encode(Sample), out var decoded));
        Assert.Equal(Sample, decoded);
    }

    [Fact]
    public void Tag_bytes_are_zero()
    {
        var bytes = StatePacketCodec.Encode(Sample);
        Assert.All(bytes[^ProtocolConstants.TagSize..], b => Assert.Equal(0, b));
    }

    [Theory]
    [InlineData(74)]
    [InlineData(76)]
    [InlineData(0)]
    public void Wrong_length_is_rejected(int length)
    {
        Assert.False(StatePacketCodec.TryRead(new byte[length], out _));
    }

    [Theory]
    [InlineData(0, 2)] // version
    [InlineData(1, 2)] // type
    [InlineData(42, 0x20)] // reserved button bit
    public void Invalid_field_is_rejected(int offset, byte value)
    {
        var bytes = StatePacketCodec.Encode(Sample);
        bytes[offset] = value;
        Assert.False(StatePacketCodec.TryRead(bytes, out _));
    }

    [Fact]
    public void Counter_delta_handles_wrap_around()
    {
        Assert.Equal(10, InputState.CounterDelta(int.MaxValue - 4, int.MinValue + 5));
        Assert.Equal(-10, InputState.CounterDelta(int.MinValue + 5, int.MaxValue - 4));
        Assert.Equal(3, InputState.CounterDelta(-1, 2));
    }
}
