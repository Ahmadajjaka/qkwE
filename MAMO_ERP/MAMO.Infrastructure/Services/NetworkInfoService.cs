using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using MAMO.Contracts.Devices;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;

namespace MAMO.Infrastructure.Services;

public sealed class NetworkInfoService : INetworkInfoService
{
    public NetworkOverviewDto GetNetworkOverview(int serverPort, LocalServerState serverState)
    {
        var interfaces = NetworkInterface.GetAllNetworkInterfaces()
            .Where(ni =>
                ni.OperationalStatus == OperationalStatus.Up &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Loopback &&
                ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
            .ToList();

        var ipv4List = new List<string>();
        string? hotspotIp = null;
        var primarySummaryParts = new List<string>();

        foreach (var ni in interfaces)
        {
            var props = ni.GetIPProperties();
            foreach (var ua in props.UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address))
                {
                    continue;
                }

                var ipString = ua.Address.ToString();
                if (!ipv4List.Contains(ipString, StringComparer.OrdinalIgnoreCase))
                {
                    ipv4List.Add(ipString);
                }

                // Windows ICS / Mobile Hotspot typically assigns 192.168.137.1 to the host adapter
                if (ipString.StartsWith("192.168.137.", StringComparison.Ordinal))
                {
                    hotspotIp = ipString;
                }
                else if (ni.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet)
                {
                    primarySummaryParts.Add($"{ni.Name}: {ipString}");
                }
            }
        }

        var hasPrimary = primarySummaryParts.Count > 0;
        var summary = hasPrimary
            ? string.Join(" | ", primarySummaryParts)
            : hotspotIp is not null
                ? $"نقطة الاتصال الاحتياطية نشطة ({hotspotIp}) — الشبكة الأساسية غير متصلة"
                : "لا يوجد اتصال نشط بالراوتر أو الشبكة المحلية حالياً";

        var stateText = serverState switch
        {
            LocalServerState.Running => "يعمل",
            LocalServerState.Starting => "جاري التشغيل",
            LocalServerState.Faulted => "متعطل",
            _ => "متوقف"
        };

        return new NetworkOverviewDto(
            HasPrimaryNetworkConnection: hasPrimary,
            PrimaryNetworkSummary: summary,
            LocalIpv4Addresses: ipv4List,
            ServerPort: serverPort,
            ServerState: stateText,
            HotspotIpAddress: hotspotIp);
    }

    public IReadOnlyList<string> GetCandidateServerUrls(int serverPort)
    {
        var overview = GetNetworkOverview(serverPort, LocalServerState.Running);
        var urls = overview.LocalIpv4Addresses
            .Select(ip => $"http://{ip}:{serverPort}")
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (urls.Count == 0)
        {
            urls.Add($"http://127.0.0.1:{serverPort}");
        }

        return urls;
    }
}
