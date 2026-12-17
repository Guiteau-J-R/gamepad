using System.Net;
using System.Net.Sockets;
using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Communication;

public sealed class UdpStats
{
    private long _received;
    private long _accepted;
    private long _dropped;
    private long _pings;

    public long Received => Interlocked.Read(ref _received);

    public long Accepted => Interlocked.Read(ref _accepted);

    public long Dropped => Interlocked.Read(ref _dropped);

    public long Pings => Interlocked.Read(ref _pings);

    internal void OnReceived() => Interlocked.Increment(ref _received);

    internal void OnAccepted() => Interlocked.Increment(ref _accepted);

    internal void OnDropped() => Interlocked.Increment(ref _dropped);

    internal void OnPing() => Interlocked.Increment(ref _pings);
}

/// <summary>Receives encrypted STATE and PING packets (PROTOCOL.md §2.5) for the active session.</summary>
public sealed class UdpInputReceiver : IAsyncDisposable
{
    private readonly SessionHost _sessions;
    private readonly Socket _socket;
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;

    public UdpInputReceiver(SessionHost sessions, int port)
    {
        _sessions = sessions;
        _socket = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp) { DualMode = true };
        _socket.Bind(new IPEndPoint(IPAddress.IPv6Any, port));
    }

    public int Port => ((IPEndPoint)_socket.LocalEndPoint!).Port;

    public UdpStats Stats { get; } = new();

    public void Start() => _loop = Task.Run(() => ReceiveLoopAsync(_stop.Token));

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        _socket.Dispose();
        if (_loop is not null)
        {
            await _loop.ConfigureAwait(false);
        }

        _stop.Dispose();
    }

    private async Task ReceiveLoopAsync(CancellationToken token)
    {
        var buffer = new byte[2048];
        var any = new IPEndPoint(IPAddress.IPv6Any, 0);
        while (!token.IsCancellationRequested)
        {
            SocketReceiveFromResult result;
            try
            {
                result = await _socket.ReceiveFromAsync(buffer, SocketFlags.None, any, token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException)
            {
                continue; // e.g. ICMP port unreachable reported for an earlier PONG
            }

            Stats.OnReceived();
            if (!Handle(buffer.AsSpan(0, result.ReceivedBytes), (IPEndPoint)result.RemoteEndPoint))
            {
                Stats.OnDropped();
            }
        }
    }

    private bool Handle(Span<byte> packet, IPEndPoint remote)
    {
        if (!AddressFilter.IsAllowed(remote.Address)
            || !PacketCrypto.TryReadHeader(packet, out var type, out var sessionId, out var seq)
            || _sessions.Current is not { } session
            || session.Id != sessionId)
        {
            return false;
        }

        var expectedSize = type switch
        {
            PacketType.State => ProtocolConstants.PacketSize,
            PacketType.Ping => ProbePacket.Size,
            _ => -1,
        };
        if (packet.Length != expectedSize)
        {
            return false;
        }

        try
        {
            if (!session.Crypto.TryOpen(packet))
            {
                return false;
            }
        }
        catch (ObjectDisposedException)
        {
            return false; // session ended concurrently
        }

        session.RemoteEndPoint = remote;
        if (type == PacketType.State)
        {
            if (!StatePacketCodec.TryRead(packet, out var state)
                || _sessions.Input.Apply(state) != ApplyResult.Accepted)
            {
                return false;
            }

            Stats.OnAccepted();
            return true;
        }

        // PING → PONG with the same payload
        if (seq <= session.LastPingId || !ProbePacket.TryRead(packet, out var ping))
        {
            return false;
        }

        session.LastPingId = seq;
        Span<byte> pong = stackalloc byte[ProbePacket.Size];
        (ping with { Type = PacketType.Pong }).Write(pong);
        try
        {
            session.Crypto.Seal(pong);
            _socket.SendTo(pong, SocketFlags.None, remote);
        }
        catch (Exception e) when (e is SocketException or ObjectDisposedException)
        {
            return false;
        }

        Stats.OnPing();
        return true;
    }
}
