namespace GamePad.Core.Protocol;

/// <summary>UDP packet types (PROTOCOL.md §2.1).</summary>
public enum PacketType : byte
{
    State = 1,
    Ping = 2,
    Pong = 3,
}
