using System.Security.Cryptography;
using System.Text.Json;

namespace GamePad.Communication;

public sealed record PairedDevice(string DeviceId, string DeviceName, DateTimeOffset PairedAt, DateTimeOffset? LastSeen);

/// <summary>Authorized phones, stored in devices.json. Only a SHA-256 hash of each token is kept.</summary>
public sealed class DeviceRegistry
{
    private const string FileName = "devices.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Lock _gate = new();
    private readonly string _path;
    private readonly TimeProvider _time;
    private List<Entry> _entries;

    public DeviceRegistry(string dataDirectory, TimeProvider? time = null)
    {
        Directory.CreateDirectory(dataDirectory);
        _path = Path.Combine(dataDirectory, FileName);
        _time = time ?? TimeProvider.System;
        _entries = Load(_path);
    }

    public event EventHandler? Changed;

    public IReadOnlyList<PairedDevice> Devices
    {
        get
        {
            lock (_gate)
            {
                return _entries.Select(e => e.ToDevice()).ToList();
            }
        }
    }

    /// <summary>Authorizes a device (replacing a previous pairing of it) and returns its new token.</summary>
    public byte[] Add(string deviceId, string deviceName)
    {
        var token = RandomNumberGenerator.GetBytes(32);
        lock (_gate)
        {
            _entries.RemoveAll(e => e.DeviceId == deviceId);
            _entries.Add(new Entry
            {
                DeviceId = deviceId,
                DeviceName = deviceName,
                TokenHash = Convert.ToBase64String(SHA256.HashData(token)),
                PairedAt = _time.GetUtcNow(),
            });
            Save();
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return token;
    }

    /// <summary>Checks a device's token. Updates its name and last-seen time on success.</summary>
    public PairedDevice? Authenticate(string deviceId, ReadOnlySpan<byte> token, string? deviceName = null)
    {
        Span<byte> hash = stackalloc byte[32];
        SHA256.HashData(token, hash);
        PairedDevice? result = null;
        lock (_gate)
        {
            var entry = _entries.FirstOrDefault(e => e.DeviceId == deviceId);
            if (entry is not null
                && CryptographicOperations.FixedTimeEquals(hash, Convert.FromBase64String(entry.TokenHash)))
            {
                entry.LastSeen = _time.GetUtcNow();
                if (!string.IsNullOrWhiteSpace(deviceName))
                {
                    entry.DeviceName = deviceName;
                }

                Save();
                result = entry.ToDevice();
            }
        }

        if (result is not null)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return result;
    }

    public bool Remove(string deviceId)
    {
        bool removed;
        lock (_gate)
        {
            removed = _entries.RemoveAll(e => e.DeviceId == deviceId) > 0;
            if (removed)
            {
                Save();
            }
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    private static List<Entry> Load(string path)
    {
        try
        {
            return JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception e) when (e is IOException or JsonException)
        {
            return [];
        }
    }

    private void Save()
    {
        var temp = _path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(_entries, JsonOptions));
        File.Move(temp, _path, overwrite: true);
    }

    private sealed class Entry
    {
        public string DeviceId { get; set; } = "";

        public string DeviceName { get; set; } = "";

        public string TokenHash { get; set; } = "";

        public DateTimeOffset PairedAt { get; set; }

        public DateTimeOffset? LastSeen { get; set; }

        public PairedDevice ToDevice() => new(DeviceId, DeviceName, PairedAt, LastSeen);
    }
}
