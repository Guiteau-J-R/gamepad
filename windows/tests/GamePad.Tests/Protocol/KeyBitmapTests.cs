using GamePad.Core.Protocol;

namespace GamePad.Tests.Protocol;

public class KeyBitmapTests
{
    [Fact]
    public void With_and_without_toggle_membership_across_all_words()
    {
        byte[] indices = [0, 63, 64, 127, 128, 191, 192, 255];
        var bitmap = KeyBitmap.Of(indices);
        Assert.Equal(indices.Length, bitmap.Count);
        Assert.All(indices, i => Assert.True(bitmap.Contains(new KeyIndex(i))));
        Assert.False(bitmap.Contains(new KeyIndex(1)));
        Assert.True(bitmap.Without(new KeyIndex(128)).Count == indices.Length - 1);
    }

    [Fact]
    public void Except_gives_pressed_and_released_keys()
    {
        var before = KeyBitmap.Of(0x11, 0x2A);    // W + Shift
        var after = KeyBitmap.Of(0x11, 0x1E);     // W + A
        Assert.Equal([new KeyIndex(0x1E)], after.Except(before).Keys());
        Assert.Equal([new KeyIndex(0x2A)], before.Except(after).Keys());
    }

    [Fact]
    public void Wire_form_round_trips()
    {
        var bitmap = KeyBitmap.Of(1, 17, 42, 200, 255);
        var bytes = new byte[32];
        bitmap.Write(bytes);
        Assert.Equal(0x02, bytes[2]);  // index 17 -> byte 2, bit 1
        Assert.Equal(bitmap, KeyBitmap.Read(bytes));
    }

    [Fact]
    public void Key_index_splits_scan_code_and_extended_flag()
    {
        var up = new KeyIndex(0xC8);
        Assert.Equal(0x48, up.ScanCode);
        Assert.True(up.IsExtended);
        Assert.Equal(up, KeyIndex.FromScanCode(0x48, extended: true));
        Assert.False(new KeyIndex(0x11).IsExtended);
    }
}
