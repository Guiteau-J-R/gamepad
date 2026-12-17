using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using GamePad.Core.Control;
using GamePad.Core.Pairing;

namespace GamePad.Communication;

/// <summary>Provides the labels of the PC's keyboard layout for <see cref="KeyboardLayoutMessage"/>.</summary>
public interface IKeyboardLayoutSource
{
    KeyboardLayoutMessage GetLayout();
}

/// <summary>TLS control channel (PROTOCOL.md §4): pairing, authentication and session lifetime.</summary>
public sealed class ControlServer : IAsyncDisposable
{
    public const int ProtocolVersion = 1;
    public static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(30);

    private readonly CompanionIdentity _identity;
    private readonly DeviceRegistry _devices;
    private readonly PairingWindow _pairing;
    private readonly SessionHost _sessions;
    private readonly IKeyboardLayoutSource _layout;
    private readonly Func<int> _udpPort;
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private Task? _acceptLoop;

    public ControlServer(
        CompanionIdentity identity,
        DeviceRegistry devices,
        PairingWindow pairing,
        SessionHost sessions,
        IKeyboardLayoutSource layout,
        Func<int> udpPort,
        int port)
    {
        _identity = identity;
        _devices = devices;
        _pairing = pairing;
        _sessions = sessions;
        _layout = layout;
        _udpPort = udpPort;
        _listener = new TcpListener(IPAddress.IPv6Any, port);
        _listener.Server.DualMode = true;
    }

    /// <summary>Raised for notable events (pairing results, rejected connections), for logs and UI.</summary>
    public event EventHandler<string>? Log;

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public void Start()
    {
        _listener.Start();
        _acceptLoop = AcceptLoopAsync(_stop.Token);
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        if (_acceptLoop is not null)
        {
            try
            {
                await _acceptLoop.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
        }

        _stop.Dispose();
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = HandleConnectionAsync(client, token);
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken serverToken)
    {
        var remote = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
        if (!AddressFilter.IsAllowed(remote))
        {
            Log?.Invoke(this, $"Rejected connection from non-private address {remote}");
            client.Dispose();
            return;
        }

        client.NoDelay = true;
        ActiveSession? session = null;
        try
        {
            var ssl = new SslStream(client.GetStream(), leaveInnerStreamOpen: false);
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
            handshake.CancelAfter(IdleTimeout);
            await ssl.AuthenticateAsServerAsync(
                new SslServerAuthenticationOptions { ServerCertificate = _identity.Certificate, ClientCertificateRequired = false },
                handshake.Token).ConfigureAwait(false);

            await using var channel = new LineChannel(ssl);
            session = await RunProtocolAsync(channel, remote!, serverToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or AuthenticationException or OperationCanceledException
                                      or InvalidDataException or SocketException or ObjectDisposedException)
        {
            // connection dropped, timed out or failed the TLS handshake
        }
        finally
        {
            if (session is not null)
            {
                _sessions.End(session);
                Log?.Invoke(this, $"Session ended: {session.Device.DeviceName}");
            }

            client.Dispose();
        }
    }

    /// <summary>Runs one connection. Returns the session it started, if any, once the connection ends.</summary>
    private async Task<ActiveSession?> RunProtocolAsync(LineChannel channel, IPAddress remote, CancellationToken serverToken)
    {
        if (await ReadAsync(channel, serverToken).ConfigureAwait(false) is not HelloMessage hello
            || string.IsNullOrWhiteSpace(hello.DeviceId))
        {
            await FailAsync(channel, ErrorCodes.BadMessage, "Expected hello with a deviceId", serverToken).ConfigureAwait(false);
            return null;
        }

        if (hello.Protocol != ProtocolVersion)
        {
            await FailAsync(channel, ErrorCodes.ProtocolMismatch, $"This PC speaks protocol {ProtocolVersion}", serverToken).ConfigureAwait(false);
            return null;
        }

        var deviceId = hello.DeviceId;
        var deviceName = string.IsNullOrWhiteSpace(hello.DeviceName) ? "Phone" : hello.DeviceName.Trim();
        await channel.WriteAsync(new HelloMessage(ProtocolVersion, PcId: _identity.PcId, PcName: _identity.PcName), serverToken).ConfigureAwait(false);

        while (true)
        {
            switch (await ReadAsync(channel, serverToken).ConfigureAwait(false))
            {
                case PairRequestMessage request:
                    if (!await PairAsync(channel, request, deviceId, deviceName, remote, serverToken).ConfigureAwait(false))
                    {
                        return null;
                    }

                    continue; // the phone may now authenticate on the same connection

                case AuthMessage auth:
                    return await RunSessionAsync(channel, auth, deviceId, deviceName, remote, serverToken).ConfigureAwait(false);

                case ByeMessage or null:
                    return null;

                default:
                    await FailAsync(channel, ErrorCodes.BadMessage, "Expected pair_request or auth", serverToken).ConfigureAwait(false);
                    return null;
            }
        }
    }

    private async Task<bool> PairAsync(
        LineChannel channel, PairRequestMessage request, string deviceId, string deviceName, IPAddress remote, CancellationToken token)
    {
        if (_pairing.Current is not { } offer)
        {
            await FailAsync(channel, ErrorCodes.PairingClosed, "Open pairing on the PC first", token).ConfigureAwait(false);
            return false;
        }

        if (request.Nonce is not { Length: PairingProof.NonceSize })
        {
            await FailAsync(channel, ErrorCodes.BadMessage, "Nonce must be 16 bytes", token).ConfigureAwait(false);
            return false;
        }

        var pcNonce = RandomNumberGenerator.GetBytes(PairingProof.NonceSize);
        await channel.WriteAsync(new PairChallengeMessage(pcNonce), token).ConfigureAwait(false);

        if (await ReadAsync(channel, token).ConfigureAwait(false) is not PairProofMessage proof)
        {
            await FailAsync(channel, ErrorCodes.BadMessage, "Expected pair_proof", token).ConfigureAwait(false);
            return false;
        }

        var key = PairingProof.DeriveKey(offer.Code, pcNonce);
        var expected = PairingProof.Compute(key, PairingRole.Phone, _identity.FingerprintBytes, request.Nonce, pcNonce, deviceId);
        if (proof.Proof is null || !PairingProof.Verify(expected, proof.Proof))
        {
            _pairing.Close(offer); // one attempt per code
            Log?.Invoke(this, $"Pairing failed from {remote} ({deviceName}): wrong code. Pairing window closed.");
            await FailAsync(channel, ErrorCodes.PairingInvalid, "Wrong pairing code", token).ConfigureAwait(false);
            return false;
        }

        if (_pairing.Current != offer)
        {
            await FailAsync(channel, ErrorCodes.PairingClosed, "The pairing window closed", token).ConfigureAwait(false);
            return false;
        }

        _pairing.Close(offer);
        var deviceToken = _devices.Add(deviceId, deviceName);
        var pcProof = PairingProof.Compute(key, PairingRole.Pc, _identity.FingerprintBytes, request.Nonce, pcNonce, deviceId);
        await channel.WriteAsync(new PairResultMessage(pcProof, deviceToken), token).ConfigureAwait(false);
        Log?.Invoke(this, $"Paired with {deviceName} ({remote})");
        return true;
    }

    private async Task<ActiveSession?> RunSessionAsync(
        LineChannel channel, AuthMessage auth, string deviceId, string deviceName, IPAddress remote, CancellationToken serverToken)
    {
        var device = auth.DeviceToken is { } t ? _devices.Authenticate(deviceId, t, deviceName) : null;
        if (device is null)
        {
            Log?.Invoke(this, $"Rejected unknown device {deviceName} ({remote})");
            await FailAsync(channel, ErrorCodes.Unauthorized, "Unknown device: pair it first", serverToken).ConfigureAwait(false);
            return null;
        }

        if (_sessions.TryStart(device, out var session) == SessionStartResult.Busy || session is null)
        {
            await FailAsync(channel, ErrorCodes.Busy, "Another phone is connected", serverToken).ConfigureAwait(false);
            return null;
        }

        Log?.Invoke(this, $"Session started: {device.DeviceName} ({remote})");
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(serverToken, session.Closed.Token);
        try
        {
            await channel.WriteAsync(new SessionStartMessage(session.Id, _udpPort(), session.Key), linked.Token).ConfigureAwait(false);
            await channel.WriteAsync(_layout.GetLayout(), linked.Token).ConfigureAwait(false);

            while (true)
            {
                var message = await channel.ReadMessageAsync(linked.Token).ConfigureAwait(false);
                if (message is null or ByeMessage)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (session.Closed.IsCancellationRequested && !serverToken.IsCancellationRequested)
        {
            // replaced by a newer session of the same device
        }

        return session;
    }

    private static async Task<ControlMessage?> ReadAsync(LineChannel channel, CancellationToken token)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(IdleTimeout);
        return await channel.ReadMessageAsync(timeout.Token).ConfigureAwait(false);
    }

    private static async Task FailAsync(LineChannel channel, string code, string message, CancellationToken token)
    {
        try
        {
            await channel.WriteAsync(new ErrorMessage(code, message), token).ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
    }
}
