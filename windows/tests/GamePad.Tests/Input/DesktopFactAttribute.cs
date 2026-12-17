namespace GamePad.Tests.Input;

/// <summary>
/// A test that injects real input on the interactive desktop. Runs only when the environment variable
/// GAMEPAD_DESKTOP_TESTS=1 is set.
/// </summary>
public sealed class DesktopFactAttribute : FactAttribute
{
    public DesktopFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("GAMEPAD_DESKTOP_TESTS") != "1")
        {
            Skip = "Injects real input; set GAMEPAD_DESKTOP_TESTS=1 to run.";
        }
    }
}
