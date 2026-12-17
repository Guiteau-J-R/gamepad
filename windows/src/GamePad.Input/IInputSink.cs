namespace GamePad.Input;

/// <summary>Receives the actions produced for one packet, in order. Implemented by <see cref="WindowsInputService"/>.</summary>
public interface IInputSink
{
    /// <summary>Injects <paramref name="actions"/> as one batch. Must not throw.</summary>
    void Send(ReadOnlySpan<InputAction> actions);
}
