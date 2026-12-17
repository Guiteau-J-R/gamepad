using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace GamePad.Communication;

public static class NetworkInfo
{
    /// <summary>Private IPv4 addresses of active interfaces; those with a default gateway first.</summary>
    public static IReadOnlyList<IPAddress> GetLanAddresses() =>
        NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up
                        && n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
            .Select(n => (Props: n.GetIPProperties(), n))
            .OrderByDescending(x => x.Props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
            .SelectMany(x => x.Props.UnicastAddresses.Select(u => u.Address))
            .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && AddressFilter.IsAllowed(a))
            .Distinct()
            .ToList();
}
