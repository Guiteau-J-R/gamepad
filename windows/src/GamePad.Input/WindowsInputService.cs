using System.Runtime.InteropServices;
using GamePad.Core.Protocol;
using static GamePad.Input.Native.NativeMethods;

namespace GamePad.Input;

/// <summary>
/// Injects actions with <c>SendInput</c>. Keys are sent as scan codes (<c>KEYEVENTF_SCANCODE</c>) because
/// many games read raw keyboard input; movement is relative.
/// </summary>
/// <remarks>
/// Windows silently drops input sent to a window of a higher integrity level (a game run as administrator)
/// unless this process is elevated too (UIPI). <c>SendInput</c> does not report that case.
/// </remarks>
public sealed unsafe class WindowsInputService : IInputSink
{
    /// <summary>Put in <c>dwExtraInfo</c> of every injected event, so our own events can be recognized ("GPAD").</summary>
    public const nuint ExtraInfoMarker = 0x47504144;

    private const int StackLimit = 32;

    /// <summary>Number of <c>SendInput</c> calls that did not insert every event.</summary>
    public int FailureCount { get; private set; }

    /// <summary>Win32 error of the last failed call.</summary>
    public int LastError { get; private set; }

    internal static int InputStructSize => sizeof(NativeInput);

    public void Send(ReadOnlySpan<InputAction> actions)
    {
        if (actions.IsEmpty)
        {
            return;
        }

        Span<NativeInput> inputs = actions.Length <= StackLimit ? stackalloc NativeInput[StackLimit] : new NativeInput[actions.Length];
        inputs = inputs[..actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            inputs[i] = Translate(actions[i]);
        }

        fixed (NativeInput* p = inputs)
        {
            var inserted = SendInput((uint)inputs.Length, p, sizeof(NativeInput));
            if (inserted != inputs.Length)
            {
                FailureCount++;
                LastError = Marshal.GetLastPInvokeError();
            }
        }
    }

    internal static NativeInput Translate(in InputAction action) => action.Kind switch
    {
        InputActionKind.KeyDown => Keyboard(action.Key, keyUp: false),
        InputActionKind.KeyUp => Keyboard(action.Key, keyUp: true),
        InputActionKind.ButtonDown => Button(action.Button, down: true),
        InputActionKind.ButtonUp => Button(action.Button, down: false),
        InputActionKind.Move => Mouse(MouseEventFMove, action.X, action.Y, 0),
        InputActionKind.Scroll => Mouse(MouseEventFWheel, 0, 0, unchecked((uint)action.X)),
        InputActionKind.HScroll => Mouse(MouseEventFHWheel, 0, 0, unchecked((uint)action.X)),
        _ => throw new ArgumentOutOfRangeException(nameof(action), action.Kind, "Unknown action kind"),
    };

    private static NativeInput Keyboard(KeyIndex key, bool keyUp)
    {
        var flags = KeyEventFScanCode;
        if (key.IsExtended)
        {
            flags |= KeyEventFExtendedKey;
        }

        if (keyUp)
        {
            flags |= KeyEventFKeyUp;
        }

        return new NativeInput
        {
            Type = InputKeyboard,
            Data = new InputUnion
            {
                Keyboard = new KeyboardInput { ScanCode = key.ScanCode, Flags = flags, ExtraInfo = ExtraInfoMarker },
            },
        };
    }

    private static NativeInput Button(MouseButtons button, bool down) => button switch
    {
        MouseButtons.Left => Mouse(down ? MouseEventFLeftDown : MouseEventFLeftUp, 0, 0, 0),
        MouseButtons.Right => Mouse(down ? MouseEventFRightDown : MouseEventFRightUp, 0, 0, 0),
        MouseButtons.Middle => Mouse(down ? MouseEventFMiddleDown : MouseEventFMiddleUp, 0, 0, 0),
        MouseButtons.X1 => Mouse(down ? MouseEventFXDown : MouseEventFXUp, 0, 0, XButton1),
        MouseButtons.X2 => Mouse(down ? MouseEventFXDown : MouseEventFXUp, 0, 0, XButton2),
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Exactly one button expected"),
    };

    private static NativeInput Mouse(uint flags, int dx, int dy, uint data) => new()
    {
        Type = InputMouse,
        Data = new InputUnion
        {
            Mouse = new MouseInput { Dx = dx, Dy = dy, MouseData = data, Flags = flags, ExtraInfo = ExtraInfoMarker },
        },
    };
}
