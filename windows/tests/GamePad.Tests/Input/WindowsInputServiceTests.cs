using GamePad.Core.Protocol;
using GamePad.Input;
using static GamePad.Input.Native.NativeMethods;

namespace GamePad.Tests.Input;

public class WindowsInputServiceTests
{
    [Fact]
    public void Native_input_struct_has_the_win32_size()
    {
        Assert.Equal(Environment.Is64BitProcess ? 40 : 28, WindowsInputService.InputStructSize);
    }

    [Fact]
    public void Extended_key_is_sent_as_scan_code_with_extended_flag()
    {
        var input = WindowsInputService.Translate(InputAction.KeyUp(new KeyIndex(0xC8)));
        Assert.Equal(InputKeyboard, input.Type);
        Assert.Equal(0x48, input.Data.Keyboard.ScanCode);
        Assert.Equal(0, input.Data.Keyboard.VirtualKey);
        Assert.Equal(KeyEventFScanCode | KeyEventFExtendedKey | KeyEventFKeyUp, input.Data.Keyboard.Flags);
        Assert.Equal(WindowsInputService.ExtraInfoMarker, input.Data.Keyboard.ExtraInfo);
    }

    [Fact]
    public void Normal_key_down_has_only_the_scan_code_flag()
    {
        var input = WindowsInputService.Translate(InputAction.KeyDown(new KeyIndex(0x11)));
        Assert.Equal(0x11, input.Data.Keyboard.ScanCode);
        Assert.Equal(KeyEventFScanCode, input.Data.Keyboard.Flags);
    }

    [Theory]
    [InlineData(MouseButtons.Left, true, MouseEventFLeftDown, 0u)]
    [InlineData(MouseButtons.Right, false, MouseEventFRightUp, 0u)]
    [InlineData(MouseButtons.Middle, true, MouseEventFMiddleDown, 0u)]
    [InlineData(MouseButtons.X1, true, MouseEventFXDown, XButton1)]
    [InlineData(MouseButtons.X2, false, MouseEventFXUp, XButton2)]
    public void Mouse_buttons_map_to_win32_flags(MouseButtons button, bool down, uint flags, uint data)
    {
        var input = WindowsInputService.Translate(down ? InputAction.ButtonDown(button) : InputAction.ButtonUp(button));
        Assert.Equal(InputMouse, input.Type);
        Assert.Equal(flags, input.Data.Mouse.Flags);
        Assert.Equal(data, input.Data.Mouse.MouseData);
    }

    [Fact]
    public void Move_is_relative()
    {
        var input = WindowsInputService.Translate(InputAction.Move(-7, 12));
        Assert.Equal(MouseEventFMove, input.Data.Mouse.Flags);
        Assert.Equal(-7, input.Data.Mouse.Dx);
        Assert.Equal(12, input.Data.Mouse.Dy);
    }

    [Fact]
    public void Negative_scroll_is_encoded_as_twos_complement()
    {
        var input = WindowsInputService.Translate(InputAction.Scroll(-120));
        Assert.Equal(MouseEventFWheel, input.Data.Mouse.Flags);
        Assert.Equal(0xFFFFFF88u, input.Data.Mouse.MouseData);
        Assert.Equal(MouseEventFHWheel, WindowsInputService.Translate(InputAction.HScroll(120)).Data.Mouse.Flags);
    }
}
