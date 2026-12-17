using GamePad.Input;

namespace GamePad.Tests.Communication;

public class KeyboardLayoutTests
{
    [Fact]
    public void Windows_names_common_keys()
    {
        var (name, labels) = KeyboardLayoutProvider.GetLayout();
        Assert.False(string.IsNullOrEmpty(name));
        Assert.True(labels.ContainsKey("17"));   // the key above S: W on QWERTY, Z on AZERTY
        Assert.True(labels.ContainsKey("57"));   // Space
        Assert.True(labels.ContainsKey("200"));  // Up arrow (extended)
    }
}
