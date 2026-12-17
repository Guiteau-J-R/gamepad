using System.Text.Json;
using System.Text.Json.Serialization;

namespace GamePad.Core.Control;

/// <summary>Control channel messages (PROTOCOL.md §4). Serialized as one JSON object per line.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(PairRequestMessage), "pair_request")]
[JsonDerivedType(typeof(PairChallengeMessage), "pair_challenge")]
[JsonDerivedType(typeof(PairProofMessage), "pair_proof")]
[JsonDerivedType(typeof(PairResultMessage), "pair_result")]
[JsonDerivedType(typeof(AuthMessage), "auth")]
[JsonDerivedType(typeof(SessionStartMessage), "session_start")]
[JsonDerivedType(typeof(KeyboardLayoutMessage), "keyboard_layout")]
[JsonDerivedType(typeof(ByeMessage), "bye")]
[JsonDerivedType(typeof(ErrorMessage), "error")]
public abstract record ControlMessage;

public sealed record HelloMessage(
    int Protocol,
    string? DeviceId = null,
    string? DeviceName = null,
    string? PcId = null,
    string? PcName = null) : ControlMessage;

public sealed record PairRequestMessage(byte[] Nonce) : ControlMessage;

public sealed record PairChallengeMessage(byte[] Nonce) : ControlMessage;

public sealed record PairProofMessage(byte[] Proof) : ControlMessage;

public sealed record PairResultMessage(byte[] Proof, byte[] DeviceToken) : ControlMessage;

public sealed record AuthMessage(byte[] DeviceToken) : ControlMessage;

public sealed record SessionStartMessage(uint Session, int UdpPort, byte[] Key) : ControlMessage;

public sealed record KeyboardLayoutMessage(string Name, IReadOnlyDictionary<string, string> Labels) : ControlMessage;

public sealed record ByeMessage : ControlMessage;

public sealed record ErrorMessage(string Code, string Message) : ControlMessage;

public static class ErrorCodes
{
    public const string ProtocolMismatch = "protocol_mismatch";
    public const string BadMessage = "bad_message";
    public const string PairingClosed = "pairing_closed";
    public const string PairingInvalid = "pairing_invalid";
    public const string Unauthorized = "unauthorized";
    public const string Busy = "busy";
}

public static class ControlCodec
{
    public const int MaxLineBytes = 64 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        AllowOutOfOrderMetadataProperties = true,
    };

    public static string Serialize(ControlMessage message) => JsonSerializer.Serialize(message, Options);

    /// <summary>Parses one line. Returns null for malformed JSON or an unknown message type.</summary>
    public static ControlMessage? TryDeserialize(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<ControlMessage>(line, Options);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
