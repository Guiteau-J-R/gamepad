using System.Security.Principal;

namespace GamePad.Input;

public static class ElevationInfo
{
    /// <summary>
    /// True when this process runs elevated (as administrator). Only an elevated process can inject
    /// input into games that run elevated.
    /// </summary>
    public static bool IsCurrentProcessElevated
    {
        get
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
    }
}
