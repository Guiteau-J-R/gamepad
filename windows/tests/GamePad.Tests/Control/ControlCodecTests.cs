using GamePad.Core.Control;

namespace GamePad.Tests.Control;

public class ControlCodecTests
{
    [Fact]
    public void Messages_serialize_with_type_first_and_camel_case()
    {
        var json = ControlCodec.Serialize(new SessionStartMessage(42, 47801, [1, 2, 3]));
        Assert.Equal("""{"type":"session_start","session":42,"udpPort":47801,"key":"AQID"}""", json);
    }

    [Fact]
    public void Null_fields_are_omitted()
    {
        var json = ControlCodec.Serialize(new HelloMessage(1, PcId: "p", PcName: "PC"));
        Assert.Equal("""{"type":"hello","protocol":1,"pcId":"p","pcName":"PC"}""", json);
    }

    [Fact]
    public void Parses_messages_with_type_anywhere()
    {
        var msg = ControlCodec.TryDeserialize("""{"deviceId":"d","protocol":1,"type":"hello","deviceName":"Pixel"}""");
        Assert.Equal(new HelloMessage(1, "d", "Pixel"), msg);
    }

    [Fact]
    public void Parses_keyboard_layout()
    {
        var msg = Assert.IsType<KeyboardLayoutMessage>(
            ControlCodec.TryDeserialize("""{"type":"keyboard_layout","name":"fr-FR","labels":{"17":"Z"}}"""));
        Assert.Equal("Z", msg.Labels["17"]);
    }

    [Theory]
    [InlineData("""{"type":"launch_missiles"}""")]
    [InlineData("""{"protocol":1}""")]
    [InlineData("not json")]
    [InlineData("""{"type":"auth","deviceToken":"%%%"}""")]
    public void Bad_messages_give_null(string line)
    {
        Assert.Null(ControlCodec.TryDeserialize(line));
    }

    [Fact]
    public void Byte_fields_round_trip_as_base64()
    {
        var token = new byte[32];
        Random.Shared.NextBytes(token);
        var back = Assert.IsType<AuthMessage>(ControlCodec.TryDeserialize(ControlCodec.Serialize(new AuthMessage(token))));
        Assert.Equal(token, back.DeviceToken);
    }
}
