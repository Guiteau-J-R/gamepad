using GamePad.Communication;
using GamePad.Input;
using QRCoder;

// GamePad companion, console edition (Phase 2). The WPF tray app comes in Phase 5.
var logOnly = args.Contains("--log-only");
var noMdns = args.Contains("--no-mdns");
if (args.Contains("--help") || args.Contains("-h"))
{
    Console.WriteLine("""
        GamePad.Host — Windows companion (console).

        Usage: GamePad.Host [--log-only] [--no-mdns]

          --log-only  print received input instead of injecting it (safe for testing)
          --no-mdns   do not advertise on the local network (phones connect by IP)

        Commands while running:  p = pair a phone   d = devices   r = remove a device
                                 s = status          q = quit
        """);
    return 0;
}

IInputSink sink = logOnly ? new ConsoleSink() : new WindowsInputService();
await using var server = new CompanionServer(
    new CompanionOptions { AdvertiseMdns = !noMdns },
    sink,
    new WindowsKeyboardLayoutSource());
server.Log += (_, message) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {message}");
server.Sessions.Started += (_, s) => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] Connected: {s.Device.DeviceName}");

try
{
    server.Start();
}
catch (System.Net.Sockets.SocketException e)
{
    Console.Error.WriteLine($"Cannot listen on ports {server.Options.ControlPort}/{server.Options.InputPort}: {e.Message}");
    Console.Error.WriteLine("Is another GamePad companion already running?");
    return 1;
}

Console.WriteLine($"GamePad companion — {server.Identity.PcName}");
Console.WriteLine($"  Addresses : {string.Join(", ", NetworkInfo.GetLanAddresses())}");
Console.WriteLine($"  Ports     : control {server.ControlPort}/tcp, input {server.InputPort}/udp");
Console.WriteLine($"  mDNS      : {(server.IsAdvertised ? "advertised as _gamepad._tcp" : "off")}");
Console.WriteLine($"  Input     : {(logOnly ? "LOG ONLY (nothing is injected)" : "injected into Windows")}" +
                  (ElevationInfo.IsCurrentProcessElevated ? ", elevated" : ", not elevated (games run as admin will ignore input)"));
Console.WriteLine($"  Paired    : {server.Devices.Devices.Count} device(s)");
Console.WriteLine("Commands: p = pair a phone, d = devices, r = remove a device, s = status, q = quit");
Console.WriteLine("If Windows Firewall asks, allow access on private networks.");

while (true)
{
    char key;
    if (Console.IsInputRedirected)
    {
        // Scripted use: one command per line. At end of input, keep serving until Ctrl+C.
        var line = Console.ReadLine();
        if (line is null)
        {
            await Task.Delay(Timeout.Infinite);
        }

        key = string.IsNullOrEmpty(line) ? ' ' : line[0];
    }
    else
    {
        key = Console.ReadKey(intercept: true).KeyChar;
    }

    switch (char.ToLowerInvariant(key))
    {
        case 'p':
            var (offer, qr) = server.OpenPairing();
            using (var data = new QRCodeGenerator().CreateQrCode(qr, QRCodeGenerator.ECCLevel.L))
            {
                Console.WriteLine(new AsciiQRCode(data).GetGraphicSmall());
            }

            Console.WriteLine($"Pairing code: {offer.DisplayCode}   (valid until {offer.ExpiresAt.ToLocalTime():HH:mm:ss}, one attempt)");
            Console.WriteLine($"Scan the QR code with the GamePad app, or enter {string.Join(" / ", NetworkInfo.GetLanAddresses())} and the code.");
            break;
        case 'd':
            var devices = server.Devices.Devices;
            Console.WriteLine(devices.Count == 0 ? "No paired devices." : "Paired devices:");
            for (var i = 0; i < devices.Count; i++)
            {
                var d = devices[i];
                Console.WriteLine($"  {i + 1}. {d.DeviceName}  paired {d.PairedAt.ToLocalTime():g}, last seen {d.LastSeen?.ToLocalTime().ToString("g", System.Globalization.CultureInfo.CurrentCulture) ?? "never"}");
            }

            break;
        case 'r':
            var list = server.Devices.Devices;
            Console.Write($"Remove which device (1-{list.Count})? ");
            if (int.TryParse(Console.ReadLine(), out var n) && n >= 1 && n <= list.Count)
            {
                if (server.Sessions.Current?.Device.DeviceId == list[n - 1].DeviceId)
                {
                    server.Sessions.EndCurrent();
                }

                server.Devices.Remove(list[n - 1].DeviceId);
                Console.WriteLine($"Removed {list[n - 1].DeviceName}. It must pair again to connect.");
            }

            break;
        case 's':
            var session = server.Sessions.Current;
            var stats = server.UdpStats;
            Console.WriteLine(session is null
                ? "No phone connected."
                : $"Connected: {session.Device.DeviceName} from {session.RemoteEndPoint}");
            Console.WriteLine($"UDP: {stats.Received} received, {stats.Accepted} state packets applied, {stats.Pings} pings, {stats.Dropped} dropped");
            break;
        case 'q':
            Console.WriteLine("Stopping; all inputs released.");
            return 0;
    }
}

internal sealed class ConsoleSink : IInputSink
{
    public void Send(ReadOnlySpan<InputAction> actions)
    {
        var parts = new string[actions.Length];
        for (var i = 0; i < actions.Length; i++)
        {
            parts[i] = actions[i].ToString();
        }

        Console.WriteLine($"[{DateTime.Now:HH:mm:ss.fff}] {string.Join(" | ", parts)}");
    }
}
