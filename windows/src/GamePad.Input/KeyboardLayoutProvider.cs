using System.Globalization;
using System.Runtime.InteropServices;

namespace GamePad.Input;

/// <summary>Names of keys in the PC's active keyboard layout (for the phone's key caps).</summary>
public static unsafe partial class KeyboardLayoutProvider
{
    /// <summary>Culture name of the active layout (e.g. "fr-FR"), and index → key name for indices 1..255.</summary>
    public static (string Name, Dictionary<string, string> Labels) GetLayout()
    {
        var labels = new Dictionary<string, string>();
        var buffer = stackalloc char[64];
        for (var index = 1; index < 256; index++)
        {
            var lParam = ((index & 0x7F) << 16) | ((index & 0x80) != 0 ? 1 << 24 : 0);
            var length = GetKeyNameTextW(lParam, buffer, 64);
            if (length > 0)
            {
                labels[index.ToString(CultureInfo.InvariantCulture)] = new string(buffer, 0, length);
            }
        }

        return (LayoutName(), labels);
    }

    private static string LayoutName()
    {
        var languageId = (int)(GetKeyboardLayout(0) & 0xFFFF);
        try
        {
            return CultureInfo.GetCultureInfo(languageId).Name;
        }
        catch (CultureNotFoundException)
        {
            return languageId.ToString("x4", CultureInfo.InvariantCulture);
        }
    }

    [LibraryImport("user32.dll", EntryPoint = "GetKeyNameTextW")]
    private static partial int GetKeyNameTextW(int lParam, char* buffer, int size);

    [LibraryImport("user32.dll")]
    private static partial nint GetKeyboardLayout(uint threadId);
}
