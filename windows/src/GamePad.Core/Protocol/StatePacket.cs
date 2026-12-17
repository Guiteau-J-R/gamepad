namespace GamePad.Core.Protocol;

/// <summary>A decoded state packet (header fields + input state).</summary>
public readonly record struct StatePacket(uint Session, uint Sequence, InputState State);
