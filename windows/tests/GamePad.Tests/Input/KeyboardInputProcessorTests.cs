using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Tests.Input;

public class KeyboardInputProcessorTests
{
    private static readonly KeyIndex A = new(0x1E);
    private static readonly KeyIndex C = new(0x2E);
    private static readonly KeyIndex Escape = new(0x01);
    private static readonly KeyIndex Ctrl = new(0x1D);
    private static readonly KeyIndex Shift = new(0x2A);
    private static readonly KeyIndex RightAlt = new(0xB8);

    [Fact]
    public void Modifiers_are_pressed_first()
    {
        var output = new List<InputAction>();
        KeyboardInputProcessor.AppendPresses(default, KeyBitmap.Of(0x1E, 0x2A, 0x01), output); // A, Shift, Esc
        Assert.Equal([InputAction.KeyDown(Shift), InputAction.KeyDown(Escape), InputAction.KeyDown(A)], output);
    }

    [Fact]
    public void Modifiers_are_released_last()
    {
        var output = new List<InputAction>();
        KeyboardInputProcessor.AppendReleases(KeyBitmap.Of(0x1D, 0x2E, 0xB8), default, output); // Ctrl, C, AltGr
        Assert.Equal([InputAction.KeyUp(C), InputAction.KeyUp(Ctrl), InputAction.KeyUp(RightAlt)], output);
    }

    [Theory]
    [InlineData(0x1D, true)]
    [InlineData(0x9D, true)]
    [InlineData(0x2A, true)]
    [InlineData(0x36, true)]
    [InlineData(0x38, true)]
    [InlineData(0xB8, true)]
    [InlineData(0xDB, true)]
    [InlineData(0xDC, true)]
    [InlineData(0x1E, false)]
    [InlineData(0x39, false)]
    [InlineData(0xC8, false)]
    public void Recognises_modifiers(int index, bool expected) =>
        Assert.Equal(expected, KeyboardInputProcessor.IsModifier(new KeyIndex((byte)index)));
}
