using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace GamePad.Tests.Input;

/// <summary>Records what Windows sees, through WH_KEYBOARD_LL / WH_MOUSE_LL hooks on a dedicated thread.</summary>
internal sealed unsafe partial class LowLevelHookRecorder : IDisposable
{
    public const uint LlkhfInjected = 0x10;
    public const uint LlmhfInjected = 0x01;
    public const uint WmKeyDown = 0x0100;
    public const uint WmKeyUp = 0x0101;
    public const uint WmMouseMove = 0x0200;

    private const int WhKeyboardLl = 13;
    private const int WhMouseLl = 14;
    private const uint WmQuit = 0x0012;

    private static LowLevelHookRecorder? s_current;

    private readonly Thread _thread;
    private readonly ManualResetEventSlim _ready = new();
    private uint _threadId;

    public LowLevelHookRecorder()
    {
        if (Interlocked.CompareExchange(ref s_current, this, null) is not null)
        {
            throw new InvalidOperationException("Only one recorder at a time");
        }

        _thread = new Thread(Loop) { IsBackground = true, Name = "LL hook" };
        _thread.Start();
        if (!_ready.Wait(TimeSpan.FromSeconds(5)))
        {
            throw new TimeoutException("Hook thread did not start");
        }
    }

    public ConcurrentQueue<(uint Message, uint ScanCode, uint Flags, nuint ExtraInfo)> Keys { get; } = new();

    public ConcurrentQueue<(uint Message, uint Flags, nuint ExtraInfo)> Mouse { get; } = new();

    public void Dispose()
    {
        _ = PostThreadMessageW(_threadId, WmQuit, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(5));
        _ready.Dispose();
        s_current = null;
    }

    private void Loop()
    {
        _threadId = GetCurrentThreadId();
        var module = GetModuleHandleW(null);
        var kb = SetWindowsHookExW(WhKeyboardLl, (nint)(delegate* unmanaged<int, nint, nint, nint>)&KeyboardProc, module, 0);
        var ms = SetWindowsHookExW(WhMouseLl, (nint)(delegate* unmanaged<int, nint, nint, nint>)&MouseProc, module, 0);
        _ready.Set();
        var msg = stackalloc byte[64];
        while (GetMessageW(msg, 0, 0, 0) > 0)
        {
        }

        _ = UnhookWindowsHookEx(kb);
        _ = UnhookWindowsHookEx(ms);
    }

    [UnmanagedCallersOnly]
    private static nint KeyboardProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && s_current is { } r)
        {
            var k = (KbdLlHookStruct*)lParam;
            r.Keys.Enqueue(((uint)wParam, k->ScanCode, k->Flags, k->ExtraInfo));
        }

        return CallNextHookEx(0, code, wParam, lParam);
    }

    [UnmanagedCallersOnly]
    private static nint MouseProc(int code, nint wParam, nint lParam)
    {
        if (code >= 0 && s_current is { } r)
        {
            var m = (MsLlHookStruct*)lParam;
            r.Mouse.Enqueue(((uint)wParam, m->Flags, m->ExtraInfo));
        }

        return CallNextHookEx(0, code, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KbdLlHookStruct
    {
        public uint VkCode;
        public uint ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsLlHookStruct
    {
        public int X;
        public int Y;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial nint SetWindowsHookExW(int idHook, nint lpfn, nint hmod, uint threadId);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(nint hhk);

    [LibraryImport("user32.dll")]
    private static partial nint CallNextHookEx(nint hhk, int code, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    private static partial int GetMessageW(void* msg, nint hwnd, uint min, uint max);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostThreadMessageW(uint threadId, uint msg, nuint wParam, nint lParam);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint GetModuleHandleW(string? name);
}
