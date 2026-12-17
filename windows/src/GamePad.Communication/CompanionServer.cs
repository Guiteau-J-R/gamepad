using System.Text.Json;
using GamePad.Core.Control;
using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Communication;

public sealed record CompanionOptions
{
    public string DataDirectory { get; init; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GamePad");

    public int ControlPort { get; init; } = ProtocolConstants.ControlPort;

    public int InputPort { get; init; } = ProtocolConstants.InputPort;

    public bool AdvertiseMdns { get; init; } = true;

    public string? PcName { get; init; }
}

/// <summary>Everything the phone talks to, wired together: identity, devices, pairing, control, UDP, mDNS.</summary>
public sealed class CompanionServer : IAsyncDisposable
{
    private readonly InputWatchdog _watchdog;
    private readonly ControlServer _control;
    private readonly UdpInputReceiver _udp;
    private DnsSdAdvertiser? _mdns;

    public CompanionServer(CompanionOptions options, IInputSink sink, IKeyboardLayoutSource layout, TimeProvider? time = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        Identity = CompanionIdentity.LoadOrCreate(options.DataDirectory, options.PcName);
        Devices = new DeviceRegistry(options.DataDirectory, time);
        Pairing = new PairingWindow(time);
        Input = new InputStateManager(sink, time);
        Sessions = new SessionHost(Input);
        _watchdog = new InputWatchdog(Input, time);
        _udp = new UdpInputReceiver(Sessions, options.InputPort);
        _control = new ControlServer(Identity, Devices, Pairing, Sessions, layout, () => _udp.Port, options.ControlPort);
        _control.Log += (_, m) => Log?.Invoke(this, m);
        _watchdog.TimedOut += (_, _) => Log?.Invoke(this, "No input from the phone for 500 ms: released all keys and buttons");
        Options = options;
    }

    public event EventHandler<string>? Log;

    public CompanionOptions Options { get; }

    public CompanionIdentity Identity { get; }

    public DeviceRegistry Devices { get; }

    public PairingWindow Pairing { get; }

    public SessionHost Sessions { get; }

    public InputStateManager Input { get; }

    public UdpStats UdpStats => _udp.Stats;

    public int ControlPort => _control.Port;

    public int InputPort => _udp.Port;

    public bool IsAdvertised => _mdns is not null;

    public void Start()
    {
        _udp.Start();
        _control.Start();
        if (Options.AdvertiseMdns)
        {
            _mdns = DnsSdAdvertiser.TryRegister(
                Identity.PcName,
                (ushort)ControlPort,
                new Dictionary<string, string> { ["v"] = "1", ["id"] = Identity.PcId, ["fp"] = Identity.Fingerprint },
                out var error);
            if (error is not null)
            {
                Log?.Invoke(this, $"mDNS advertising unavailable ({error}); phones can still connect by IP address");
            }
        }
    }

    /// <summary>Opens the pairing window and returns the code and the QR payload.</summary>
    public (PairingOffer Offer, string QrPayload) OpenPairing(string? host = null)
    {
        var offer = Pairing.Open();
        var lan = NetworkInfo.GetLanAddresses();
        host ??= lan.Count > 0 ? lan[0].ToString() : "127.0.0.1";
        var qr = JsonSerializer.Serialize(new
        {
            v = 1,
            host,
            port = ControlPort,
            fp = Identity.Fingerprint,
            code = offer.Code,
            pcId = Identity.PcId,
            pcName = Identity.PcName,
        });
        return (offer, qr);
    }

    public async ValueTask DisposeAsync()
    {
        _mdns?.Dispose();
        await _control.DisposeAsync().ConfigureAwait(false);
        await _udp.DisposeAsync().ConfigureAwait(false);
        Sessions.EndCurrent();
        _watchdog.Dispose();
        Input.Dispose();
        Identity.Dispose();
    }
}
