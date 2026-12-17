using GamePad.Input;
using GamePad.Replay;

if (args.Length == 0 || args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("""
        GamePad.Replay — plays a script of phone input through the Windows input engine.

        Usage: GamePad.Replay <script.gpr> [--dry-run] [--verbose]

          --dry-run   do not inject anything; print the actions and run in simulated time
          --verbose   also print every injected action in real mode

        Real mode injects keyboard and mouse input into the focused window.
        Sample scripts are in the 'scripts' folder next to this program.
        """);
    return args.Length == 0 ? 1 : 0;
}

var scriptPath = args.First(a => !a.StartsWith("--", StringComparison.Ordinal));
var dryRun = args.Contains("--dry-run");
var verbose = args.Contains("--verbose");

if (!File.Exists(scriptPath) && File.Exists(Path.Combine(AppContext.BaseDirectory, "scripts", scriptPath)))
{
    scriptPath = Path.Combine(AppContext.BaseDirectory, "scripts", scriptPath);
}

var keys = KeyNames.LoadDefault();
IReadOnlyList<ScriptCommand> commands;
try
{
    commands = ReplayScript.Parse(File.ReadAllText(scriptPath), keys);
}
catch (Exception e) when (e is ScriptException or IOException)
{
    Console.Error.WriteLine($"{scriptPath}: {e.Message}");
    return 2;
}

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

IReplayClock clock = dryRun ? new ManualClock() : new RealClock();
var logSink = new LogSink(Console.Out, clock.Time);
var windows = dryRun ? null : new WindowsInputService();
IInputSink sink = windows is null ? logSink : verbose ? new TeeSink(windows, logSink) : windows;
FocusGuardSink? guard = null;
if (!dryRun)
{
    // Never type into the terminal this tool was started from.
    guard = new FocusGuardSink(sink, cts.Cancel);
    sink = guard;
}

Console.WriteLine($"Script: {Path.GetFileName(scriptPath)} ({commands.Count} commands), mode: {(dryRun ? "dry run" : "REAL INPUT")}");
if (!dryRun)
{
    Console.WriteLine(ElevationInfo.IsCurrentProcessElevated
        ? "Running elevated: input reaches games run as administrator too."
        : "Not elevated: games run as administrator will not receive input (Windows UIPI).");
    Console.WriteLine("Press Ctrl+C to stop; all held inputs are released on exit.");
    Console.WriteLine("Input is blocked while this terminal window has focus: click into the target window during the countdown.");
}

var manager = new InputStateManager(sink, clock.Time);
var runner = new ReplayRunner(manager, clock, keys, Console.Out);
var exitCode = 0;
try
{
    runner.Run(commands, cts.Token);
}
catch (OperationCanceledException)
{
    if (guard is { Blocked: true })
    {
        Console.WriteLine("Stopped: the terminal still had focus, so no input was sent to it.");
        Console.WriteLine("Run again and click into the target window during the countdown.");
        exitCode = 4;
    }
    else
    {
        Console.WriteLine("Stopped. All inputs released.");
        exitCode = 130;
    }
}
finally
{
    (clock as IDisposable)?.Dispose();
}

var s = runner.Stats;
Console.WriteLine($"Packets: {s.PacketsSent} delivered, {s.PacketsLost} lost, {s.PacketsRejected} rejected; timeouts: {s.Timeouts}");
if (windows is { FailureCount: > 0 })
{
    Console.WriteLine($"SendInput failed {windows.FailureCount} time(s), last Win32 error {windows.LastError}.");
    exitCode = exitCode == 0 ? 3 : exitCode;
}

return exitCode;
