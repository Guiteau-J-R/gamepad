using System.Runtime.InteropServices;

namespace GamePad.Communication;

/// <summary>
/// Advertises <c>&lt;name&gt;._gamepad._tcp.local</c> through the Windows DNS-SD API (Windows 10 1809+),
/// so Windows' own mDNS responder answers for us (PROTOCOL.md §1.1).
/// </summary>
public sealed unsafe partial class DnsSdAdvertiser : IDisposable
{
    public const string ServiceType = "_gamepad._tcp.local";

    private const uint DnsQueryRequestVersion1 = 1;
    private const uint DnsRequestPending = 9506;

    private DnsServiceRegisterRequest* _request;
    private nint _instance;
    private readonly List<nint> _strings = [];

    private DnsSdAdvertiser()
    {
    }

    /// <summary>Last registration status reported by Windows (0 = success); -1 until known.</summary>
    public static int LastStatus { get; private set; } = -1;

    /// <summary>Registers the service. Returns null (and does nothing) if the API is unavailable or fails.</summary>
    public static DnsSdAdvertiser? TryRegister(string instanceName, ushort port, IReadOnlyDictionary<string, string> txt, out string? error)
    {
        error = null;
        var advertiser = new DnsSdAdvertiser();
        try
        {
            var safeName = Sanitize(instanceName);
            var serviceName = advertiser.Native($"{safeName}.{ServiceType}");
            var hostName = advertiser.Native($"{Sanitize(Environment.MachineName)}.local");
            var keys = (nint*)NativeMemory.Alloc((nuint)txt.Count, (nuint)sizeof(nint));
            var values = (nint*)NativeMemory.Alloc((nuint)txt.Count, (nuint)sizeof(nint));
            var i = 0;
            foreach (var (k, v) in txt)
            {
                keys[i] = advertiser.Native(k);
                values[i] = advertiser.Native(v);
                i++;
            }

            advertiser._instance = DnsServiceConstructInstance(
                serviceName, hostName, null, null, port, 0, 0, (uint)txt.Count, keys, values);
            NativeMemory.Free(keys);
            NativeMemory.Free(values);
            if (advertiser._instance == 0)
            {
                error = "DnsServiceConstructInstance failed";
                advertiser.Dispose();
                return null;
            }

            advertiser._request = (DnsServiceRegisterRequest*)NativeMemory.AllocZeroed((nuint)sizeof(DnsServiceRegisterRequest));
            advertiser._request->Version = DnsQueryRequestVersion1;
            advertiser._request->ServiceInstance = advertiser._instance;
            advertiser._request->RegisterCompletionCallback = (nint)(delegate* unmanaged<uint, nint, nint, void>)&OnRegistered;

            var status = DnsServiceRegister(advertiser._request, null);
            if (status != DnsRequestPending)
            {
                error = $"DnsServiceRegister returned {status}";
                advertiser.FreeNative();
                return null;
            }

            return advertiser;
        }
        catch (Exception e) when (e is EntryPointNotFoundException or DllNotFoundException)
        {
            error = "DNS-SD API not available on this Windows version";
            advertiser.FreeNative();
            return null;
        }
    }

    public void Dispose()
    {
        if (_request is not null)
        {
            _request->RegisterCompletionCallback = 0;
            _ = DnsServiceDeRegister(_request, null);
        }

        FreeNative();
    }

    /// <summary>DNS labels: letters, digits and '-', at most 63 characters.</summary>
    private static string Sanitize(string name)
    {
        var chars = name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray();
        var s = new string(chars).Trim('-');
        return s.Length == 0 ? "GamePad-PC" : s[..Math.Min(63, s.Length)];
    }

    [UnmanagedCallersOnly]
    private static void OnRegistered(uint status, nint context, nint instance)
    {
        LastStatus = (int)status;
        if (instance != 0)
        {
            DnsServiceFreeInstance(instance);
        }
    }

    private nint Native(string s)
    {
        var p = Marshal.StringToHGlobalUni(s);
        _strings.Add(p);
        return p;
    }

    private void FreeNative()
    {
        if (_instance != 0)
        {
            DnsServiceFreeInstance(_instance);
            _instance = 0;
        }

        if (_request is not null)
        {
            NativeMemory.Free(_request);
            _request = null;
        }

        foreach (var p in _strings)
        {
            Marshal.FreeHGlobal(p);
        }

        _strings.Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DnsServiceRegisterRequest
    {
        public uint Version;
        public uint InterfaceIndex;
        public nint ServiceInstance;
        public nint RegisterCompletionCallback;
        public nint QueryContext;
        public nint Credentials;
        public int UnicastEnabled;
    }

    [LibraryImport("dnsapi.dll")]
    private static partial nint DnsServiceConstructInstance(
        nint serviceName, nint hostName, uint* ip4, void* ip6, ushort port, ushort priority, ushort weight,
        uint propertiesCount, nint* keys, nint* values);

    [LibraryImport("dnsapi.dll")]
    private static partial void DnsServiceFreeInstance(nint instance);

    [LibraryImport("dnsapi.dll")]
    private static partial uint DnsServiceRegister(DnsServiceRegisterRequest* request, void* cancel);

    [LibraryImport("dnsapi.dll")]
    private static partial uint DnsServiceDeRegister(DnsServiceRegisterRequest* request, void* cancel);
}
