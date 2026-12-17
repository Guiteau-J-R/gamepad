using GamePad.Core.Control;
using GamePad.Input;

namespace GamePad.Communication;

public sealed class WindowsKeyboardLayoutSource : IKeyboardLayoutSource
{
    public KeyboardLayoutMessage GetLayout()
    {
        var (name, labels) = KeyboardLayoutProvider.GetLayout();
        return new KeyboardLayoutMessage(name, labels);
    }
}
