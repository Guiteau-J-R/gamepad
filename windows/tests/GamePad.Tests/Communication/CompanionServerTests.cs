using GamePad.Communication;
using GamePad.Core.Control;
using GamePad.Core.Protocol;
using GamePad.Input;
using GamePad.Tests.Input;

namespace GamePad.Tests.Communication;

public sealed class CompanionServerTests : IAsyncLifetime
{
    private static readonly KeyIndex W = new(0x11);

    private readonly string _dataDir = Path.Combine(Path.GetTempPath(), "gamepad-tests", Guid.NewGuid().ToString("N"));
    private readonly RecordingSink _sink = new();
    private CompanionServer _server = null!;

    public Task InitializeAsync()
    {
        _server = CreateServer();
        _server.Start();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        try
        {
            Directory.Delete(_dataDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private CompanionServer CreateServer() => new(
        new CompanionOptions { DataDirectory = _dataDir, ControlPort = 0, InputPort = 0, AdvertiseMdns = false, PcName = "TEST-PC" },
        _sink,
        new FixedLayout());

    private async Task<(FakePhone Phone, byte[] Token)> PairNewPhoneAsync(string deviceId = "phone-1")
    {
        var (offer, _) = _server.OpenPairing();
        var phone = await FakePhone.ConnectAsync(_server.ControlPort, deviceId);
        var (token, error) = await phone.PairAsync(offer.DisplayCode);
        Assert.Null(error);
        return (phone, token!);
    }

    private static void WaitFor(Func<bool> condition, string what) =>
        Assert.True(SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(5)), $"timed out waiting for {what}");

    [Fact]
    public async Task Phone_sees_the_pc_certificate_fingerprint()
    {
        await using var phone = await FakePhone.ConnectAsync(_server.ControlPort);
        Assert.Equal(_server.Identity.FingerprintBytes, phone.ObservedFingerprint);
    }

    [Fact]
    public async Task Pair_then_session_injects_input_answers_pings_and_releases_on_bye()
    {
        var (phone, token) = await PairNewPhoneAsync();
        await using var _ = phone;
        Assert.Null(_server.Pairing.Current); // window closes after a pairing
        Assert.Single(_server.Devices.Devices);

        var (start, layout, error) = await phone.AuthAsync(token);
        Assert.Null(error);
        Assert.Equal(_server.InputPort, start!.UdpPort);
        Assert.Equal("xx-TEST", layout!.Name);

        phone.SendState(InputState.Empty with { Keys = KeyBitmap.Of(0x11), MoveX = 5 });
        WaitFor(() => _sink.All.Contains(InputAction.KeyDown(W)), "W pressed");

        Assert.Equal(0x1122334455667788UL, await phone.PingAsync(0x1122334455667788UL));

        await phone.SendAsync(new ByeMessage());
        WaitFor(() => _sink.All.Contains(InputAction.KeyUp(W)), "W released on bye");
        WaitFor(() => _server.Sessions.Current is null, "session end");
    }

    [Fact]
    public async Task Dropped_connection_releases_held_keys()
    {
        var (phone, token) = await PairNewPhoneAsync();
        await phone.AuthAsync(token);
        phone.SendState(InputState.Empty with { Keys = KeyBitmap.Of(0x11) });
        WaitFor(() => _sink.All.Contains(InputAction.KeyDown(W)), "W pressed");

        await phone.DisposeAsync(); // no bye: the TCP connection just closes

        WaitFor(() => _sink.All.Contains(InputAction.KeyUp(W)), "W released");
    }

    [Fact]
    public async Task Wrong_code_is_rejected_and_closes_the_pairing_window()
    {
        var (offer, _) = _server.OpenPairing();
        var wrong = offer.Code[0] == 'A' ? "B" + offer.Code[1..] : "A" + offer.Code[1..];

        await using (var attacker = await FakePhone.ConnectAsync(_server.ControlPort, "attacker"))
        {
            var (token, error) = await attacker.PairAsync(wrong);
            Assert.Null(token);
            Assert.Equal(ErrorCodes.PairingInvalid, error!.Code);
        }

        Assert.Null(_server.Pairing.Current);
        await using var phone = await FakePhone.ConnectAsync(_server.ControlPort);
        var (_, closed) = await phone.PairAsync(offer.Code);
        Assert.Equal(ErrorCodes.PairingClosed, closed!.Code); // the right code no longer works either
        Assert.Empty(_server.Devices.Devices);
    }

    [Fact]
    public async Task Pairing_requires_an_open_window()
    {
        await using var phone = await FakePhone.ConnectAsync(_server.ControlPort);
        var (_, error) = await phone.PairAsync("00000000");
        Assert.Equal(ErrorCodes.PairingClosed, error!.Code);
    }

    [Fact]
    public async Task Unknown_token_is_unauthorized()
    {
        await using var phone = await FakePhone.ConnectAsync(_server.ControlPort);
        var (_, _, error) = await phone.AuthAsync(new byte[32]);
        Assert.Equal(ErrorCodes.Unauthorized, error!.Code);
    }

    [Fact]
    public async Task Second_device_is_busy_but_same_device_replaces_its_session()
    {
        var (first, token1) = await PairNewPhoneAsync("phone-1");
        await using var _1 = first;
        await first.AuthAsync(token1);

        var (second, token2) = await PairNewPhoneAsync("phone-2");
        await using var _2 = second;
        var (_, _, busy) = await second.AuthAsync(token2);
        Assert.Equal(ErrorCodes.Busy, busy!.Code);

        await using var again = await FakePhone.ConnectAsync(_server.ControlPort, "phone-1");
        var (start, _, error) = await again.AuthAsync(token1);
        Assert.Null(error);
        Assert.Equal(start!.Session, _server.Sessions.Current!.Id);
        Assert.Null(await first.ReadAsync()); // the replaced connection is closed
    }

    [Fact]
    public async Task Packets_with_wrong_key_or_session_are_dropped()
    {
        var (phone, token) = await PairNewPhoneAsync();
        await using var _ = phone;
        await phone.AuthAsync(token);

        using var wrongKey = new PacketCrypto(PacketCrypto.NewKey());
        phone.SendState(InputState.Empty with { Keys = KeyBitmap.Of(0x11) }, crypto: wrongKey);
        phone.SendState(InputState.Empty with { Keys = KeyBitmap.Of(0x11) }, session: phone.Session + 1);
        WaitFor(() => _server.UdpStats.Dropped >= 2, "2 dropped packets");
        Assert.DoesNotContain(InputAction.KeyDown(W), _sink.All);
    }

    [Fact]
    public async Task Pairing_and_certificate_survive_a_restart()
    {
        var (phone, token) = await PairNewPhoneAsync();
        await phone.DisposeAsync();
        var fingerprint = _server.Identity.Fingerprint;

        await _server.DisposeAsync();
        _server = CreateServer();
        _server.Start();

        Assert.Equal(fingerprint, _server.Identity.Fingerprint);
        await using var again = await FakePhone.ConnectAsync(_server.ControlPort);
        var (_, _, error) = await again.AuthAsync(token);
        Assert.Null(error);
    }

    private sealed class FixedLayout : IKeyboardLayoutSource
    {
        public KeyboardLayoutMessage GetLayout() => new("xx-TEST", new Dictionary<string, string> { ["17"] = "Z" });
    }
}
