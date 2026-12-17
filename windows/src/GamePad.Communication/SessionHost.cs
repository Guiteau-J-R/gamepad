using System.Net;
using System.Security.Cryptography;
using GamePad.Core.Protocol;
using GamePad.Input;

namespace GamePad.Communication;

/// <summary>The one active session: which device, its id and packet key.</summary>
public sealed class ActiveSession : IDisposable
{
    internal ActiveSession(uint id, PairedDevice device, byte[] key)
    {
        Id = id;
        Device = device;
        Key = key;
        Crypto = new PacketCrypto(key);
    }

    public uint Id { get; }

    public PairedDevice Device { get; }

    internal byte[] Key { get; }

    internal PacketCrypto Crypto { get; }

    /// <summary>Cancelled when the session is replaced or ended, to close its control connection.</summary>
    internal CancellationTokenSource Closed { get; } = new();

    /// <summary>Last UDP source address of the phone.</summary>
    public IPEndPoint? RemoteEndPoint { get; internal set; }

    internal uint LastPingId { get; set; }

    public void Dispose()
    {
        Closed.Dispose();
        Crypto.Dispose();
    }
}

public enum SessionStartResult
{
    Started,
    Busy,
}

/// <summary>Owns the active session and the link to the <see cref="InputStateManager"/>. Thread-safe.</summary>
public sealed class SessionHost(InputStateManager input)
{
    private readonly Lock _gate = new();
    private ActiveSession? _current;

    public event EventHandler<ActiveSession>? Started;

    public event EventHandler<ActiveSession>? Ended;

    public ActiveSession? Current => Volatile.Read(ref _current);

    public InputStateManager Input { get; } = input;

    /// <summary>
    /// Starts a session for <paramref name="device"/>. A device that already has the session replaces it;
    /// any other device gets <see cref="SessionStartResult.Busy"/>.
    /// </summary>
    public SessionStartResult TryStart(PairedDevice device, out ActiveSession? session)
    {
        ActiveSession? replaced;
        lock (_gate)
        {
            session = null;
            replaced = _current;
            if (replaced is not null && replaced.Device.DeviceId != device.DeviceId)
            {
                return SessionStartResult.Busy;
            }

            uint id;
            do
            {
                id = BitConverter.ToUInt32(RandomNumberGenerator.GetBytes(4));
            }
            while (id == 0 || id == replaced?.Id);

            session = new ActiveSession(id, device, PacketCrypto.NewKey());
            Input.BeginSession(id); // releases whatever the replaced session held
            Volatile.Write(ref _current, session);
        }

        if (replaced is not null)
        {
            replaced.Closed.Cancel();
            Ended?.Invoke(this, replaced);
        }

        Started?.Invoke(this, session);
        return SessionStartResult.Started;
    }

    /// <summary>Ends <paramref name="session"/> if it is still the active one, releasing all inputs.</summary>
    public void End(ActiveSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        lock (_gate)
        {
            if (!ReferenceEquals(_current, session))
            {
                return;
            }

            Input.EndSession();
            Volatile.Write(ref _current, null);
        }

        session.Closed.Cancel();
        Ended?.Invoke(this, session);
    }

    public void EndCurrent()
    {
        if (Current is { } s)
        {
            End(s);
        }
    }
}
