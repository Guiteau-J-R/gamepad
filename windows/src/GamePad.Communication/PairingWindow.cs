using GamePad.Core.Pairing;

namespace GamePad.Communication;

public sealed record PairingOffer(string Code, DateTimeOffset ExpiresAt)
{
    public string DisplayCode => PairingCode.Format(Code);
}

/// <summary>
/// The pairing window: while open, one phone may pair using the current code. It closes after a
/// successful pairing, after one wrong proof, or when it expires (PROTOCOL.md §4.1).
/// </summary>
public sealed class PairingWindow(TimeProvider? time = null)
{
    public static readonly TimeSpan DefaultDuration = TimeSpan.FromMinutes(2);

    private readonly Lock _gate = new();
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private PairingOffer? _offer;

    public event EventHandler? Changed;

    /// <summary>The open offer, or null if the window is closed or expired.</summary>
    public PairingOffer? Current
    {
        get
        {
            lock (_gate)
            {
                return _offer is not null && _offer.ExpiresAt > _time.GetUtcNow() ? _offer : null;
            }
        }
    }

    public PairingOffer Open(TimeSpan? duration = null)
    {
        var offer = new PairingOffer(PairingCode.Generate(), _time.GetUtcNow() + (duration ?? DefaultDuration));
        lock (_gate)
        {
            _offer = offer;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return offer;
    }

    /// <summary>Closes the window if <paramref name="offer"/> is still the current one.</summary>
    public void Close(PairingOffer? offer = null)
    {
        lock (_gate)
        {
            if (_offer is null || (offer is not null && !ReferenceEquals(offer, _offer)))
            {
                return;
            }

            _offer = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }
}
