using GamePad.Input;

namespace GamePad.Tests.Input;

internal sealed class RecordingSink : IInputSink
{
    public List<InputAction[]> Batches { get; } = [];

    public IEnumerable<InputAction> All => Batches.SelectMany(b => b);

    public InputAction[] Last => Batches[^1];

    public void Send(ReadOnlySpan<InputAction> actions) => Batches.Add(actions.ToArray());

    public void Clear() => Batches.Clear();
}
