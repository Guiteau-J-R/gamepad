using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Tests.Input;

/// <summary>End-to-end: actions go through real SendInput and are observed by low-level hooks.</summary>
public class SendInputDesktopTests
{
    private static readonly KeyIndex F24 = new(0x76); // no visible effect in normal apps

    [DesktopFact]
    public void Injected_keys_and_moves_reach_windows_with_scan_code_and_marker()
    {
        using var hooks = new LowLevelHookRecorder();
        var service = new WindowsInputService();

        service.Send([InputAction.KeyDown(F24), InputAction.KeyUp(F24), InputAction.Move(1, 0), InputAction.Move(-1, 0)]);

        Assert.Equal(0, service.FailureCount);
        Assert.True(SpinWait.SpinUntil(() => hooks.Keys.Count >= 2 && hooks.Mouse.Count >= 2, TimeSpan.FromSeconds(2)),
            $"hooks saw {hooks.Keys.Count} key and {hooks.Mouse.Count} mouse events");

        var keys = hooks.Keys.Where(k => k.ExtraInfo == WindowsInputService.ExtraInfoMarker).ToList();
        Assert.Equal([LowLevelHookRecorder.WmKeyDown, LowLevelHookRecorder.WmKeyUp], keys.Select(k => k.Message));
        Assert.All(keys, k =>
        {
            Assert.Equal(0x76u, k.ScanCode);
            Assert.NotEqual(0u, k.Flags & LowLevelHookRecorder.LlkhfInjected);
        });

        var moves = hooks.Mouse.Where(m => m.ExtraInfo == WindowsInputService.ExtraInfoMarker).ToList();
        Assert.Equal(2, moves.Count);
        Assert.All(moves, m =>
        {
            Assert.Equal(LowLevelHookRecorder.WmMouseMove, m.Message);
            Assert.NotEqual(0u, m.Flags & LowLevelHookRecorder.LlmhfInjected);
        });
    }
}
