using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using GamePad.Communication;
using GamePad.Core.Control;
using GamePad.Core.Pairing;
using GamePad.Core.Protocol;

namespace GamePad.Tests.Communication;

/// <summary>Test double of the Android app: TLS control client and encrypted UDP sender.</summary>
internal sealed class FakePhone : IAsyncDisposable
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    private readonly TcpClient _tcp;
    private readonly LineChannel _channel;
    private UdpClient? _udp;
    private PacketCrypto? _crypto;
    private uint _seq;
    private uint _pingId;

    private FakePhone(TcpClient tcp, LineChannel channel, byte[] fingerprint, string deviceId)
    {
        _tcp = tcp;
        _channel = channel;
        ObservedFingerprint = fingerprint;
        DeviceId = deviceId;
    }

    public byte[] ObservedFingerprint { get; }

    public string DeviceId { get; }

    public uint Session { get; private set; }

    public static async Task<FakePhone> ConnectAsync(int port, string deviceId = "phone-1", string name = "Test Phone")
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync("127.0.0.1", port);
        byte[]? fp = null;
        var ssl = new SslStream(tcp.GetStream());
        await ssl.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
        {
            TargetHost = "gamepad",
            RemoteCertificateValidationCallback = (_, cert, _, _) =>
            {
                fp = SHA256.HashData(cert!.GetRawCertData());
                return true;
            },
        });

        var phone = new FakePhone(tcp, new LineChannel(ssl), fp!, deviceId);
        await phone.SendAsync(new HelloMessage(1, deviceId, name));
        Assert.IsType<HelloMessage>(await phone.ReadAsync());
        return phone;
    }

    public async Task<ControlMessage?> ReadAsync()
    {
        using var cts = new CancellationTokenSource(Timeout);
        try
        {
            return await _channel.ReadMessageAsync(cts.Token);
        }
        catch (IOException)
        {
            return null; // connection closed by the server
        }
    }

    public Task SendAsync(ControlMessage message) => _channel.WriteAsync(message, CancellationToken.None);

    /// <summary>Runs the pairing exchange. Returns the token, or the error the PC sent.</summary>
    public async Task<(byte[]? Token, ErrorMessage? Error)> PairAsync(string code)
    {
        var phoneNonce = RandomNumberGenerator.GetBytes(16);
        await SendAsync(new PairRequestMessage(phoneNonce));
        var reply = await ReadAsync();
        if (reply is ErrorMessage early)
        {
            return (null, early);
        }

        var challenge = Assert.IsType<PairChallengeMessage>(reply);
        var key = PairingProof.DeriveKey(PairingCode.Normalize(code)!, challenge.Nonce);
        await SendAsync(new PairProofMessage(
            PairingProof.Compute(key, PairingRole.Phone, ObservedFingerprint, phoneNonce, challenge.Nonce, DeviceId)));

        var result = await ReadAsync();
        if (result is ErrorMessage error)
        {
            return (null, error);
        }

        var pairResult = Assert.IsType<PairResultMessage>(result);
        var expected = PairingProof.Compute(key, PairingRole.Pc, ObservedFingerprint, phoneNonce, challenge.Nonce, DeviceId);
        Assert.True(PairingProof.Verify(expected, pairResult.Proof), "PC proof does not match");
        return (pairResult.DeviceToken, null);
    }

    /// <summary>Authenticates and opens the UDP side. Returns the session start and layout, or the error.</summary>
    public async Task<(SessionStartMessage? Start, KeyboardLayoutMessage? Layout, ErrorMessage? Error)> AuthAsync(byte[] token)
    {
        await SendAsync(new AuthMessage(token));
        var reply = await ReadAsync();
        if (reply is ErrorMessage error)
        {
            return (null, null, error);
        }

        var start = Assert.IsType<SessionStartMessage>(reply);
        var layout = Assert.IsType<KeyboardLayoutMessage>(await ReadAsync());
        Session = start.Session;
        _crypto = new PacketCrypto(start.Key);
        _udp = new UdpClient("127.0.0.1", start.UdpPort);
        _seq = 0;
        return (start, layout, null);
    }

    public void SendState(InputState state, PacketCrypto? crypto = null, uint? session = null)
    {
        var packet = StatePacketCodec.Encode(new StatePacket(session ?? Session, ++_seq, state));
        (crypto ?? _crypto!).Seal(packet);
        _udp!.Send(packet);
    }

    public async Task<ulong?> PingAsync(ulong payload)
    {
        var packet = new byte[ProbePacket.Size];
        new ProbePacket(PacketType.Ping, Session, ++_pingId, payload).Write(packet);
        _crypto!.Seal(packet);
        await _udp!.SendAsync(packet);

        using var cts = new CancellationTokenSource(Timeout);
        var result = await _udp.ReceiveAsync(cts.Token);
        var pong = result.Buffer;
        return _crypto.TryOpen(pong) && ProbePacket.TryRead(pong, out var p) && p.Type == PacketType.Pong && p.Id == _pingId
            ? p.Payload
            : null;
    }

    public async ValueTask DisposeAsync()
    {
        _udp?.Dispose();
        _crypto?.Dispose();
        await _channel.DisposeAsync();
        _tcp.Dispose();
    }
}
