using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MAMO.Contracts.Devices;
using MAMO.Core.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MAMO.Server.Services;

/// <summary>
/// Broadcasts server presence on LAN (router or Windows Mobile Hotspot) and responds immediately
/// to Android discovery probes on UDP port 5052 so phones rediscover the server IP automatically.
/// </summary>
public sealed class UdpDiscoveryBroadcaster : BackgroundService
{
    public const int BroadcastPort = 5051;
    public const int ProbeListenPort = 5052;
    private const string ProbeMagic = "MAMO_ERP_DISCOVER";

    private readonly INetworkInfoService _networkInfo;
    private readonly ILocalServerController _serverController;
    private readonly ILogger<UdpDiscoveryBroadcaster> _logger;

    public UdpDiscoveryBroadcaster(
        INetworkInfoService networkInfo,
        ILocalServerController serverController,
        ILogger<UdpDiscoveryBroadcaster> logger)
    {
        _networkInfo = networkInfo;
        _serverController = serverController;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var probeTask = ListenForProbesAsync(stoppingToken);
        var broadcastTask = PeriodicBroadcastAsync(stoppingToken);
        await Task.WhenAll(probeTask, broadcastTask);
    }

    private async Task PeriodicBroadcastAsync(CancellationToken ct)
    {
        using var udp = new UdpClient { EnableBroadcast = true };
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var payload = BuildAnnouncementBytes();
                var targets = GetBroadcastEndpoints(BroadcastPort);
                foreach (var endpoint in targets)
                {
                    await udp.SendAsync(payload, payload.Length, endpoint);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                _logger.LogDebug(ex, "LAN UDP discovery broadcast skipped on current cycle.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }
    }

    private async Task ListenForProbesAsync(CancellationToken ct)
    {
        UdpClient? listener = null;
        try
        {
            listener = new UdpClient(new IPEndPoint(IPAddress.Any, ProbeListenPort));
            while (!ct.IsCancellationRequested)
            {
                var result = await listener.ReceiveAsync(ct);
                var message = Encoding.UTF8.GetString(result.Buffer);
                if (message.StartsWith(ProbeMagic, StringComparison.Ordinal))
                {
                    var reply = BuildAnnouncementBytes();
                    await listener.SendAsync(reply, reply.Length, result.RemoteEndPoint);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "UDP probe listener stopped.");
        }
        finally
        {
            listener?.Dispose();
        }
    }

    private byte[] BuildAnnouncementBytes()
    {
        var overview = _networkInfo.GetNetworkOverview(_serverController.Port, _serverController.State);
        var urls = _networkInfo.GetCandidateServerUrls(_serverController.Port);
        var announcement = new ServerDiscoveryAnnouncement(
            ServiceName: "MAMO_ERP",
            StoreName: "إدارة أحمد نوار المامو",
            ServerId: _serverController.ServerId,
            ApiPort: _serverController.Port,
            CandidateBaseUrls: urls,
            HotspotActive: overview.HotspotIpAddress is not null,
            TimestampUtc: DateTime.UtcNow);

        return Encoding.UTF8.GetBytes(JsonSerializer.Serialize(announcement));
    }

    private static IReadOnlyList<IPEndPoint> GetBroadcastEndpoints(int port)
    {
        var endpoints = new List<IPEndPoint> { new(IPAddress.Broadcast, port) };

        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask is null)
                    {
                        continue;
                    }

                    var ipBytes = ua.Address.GetAddressBytes();
                    var maskBytes = ua.IPv4Mask.GetAddressBytes();
                    var broadcastBytes = new byte[4];
                    for (var i = 0; i < 4; i++)
                    {
                        broadcastBytes[i] = (byte)(ipBytes[i] | ~maskBytes[i]);
                    }

                    var broadcastIp = new IPAddress(broadcastBytes);
                    if (!endpoints.Any(e => e.Address.Equals(broadcastIp)))
                    {
                        endpoints.Add(new IPEndPoint(broadcastIp, port));
                    }
                }
            }
        }
        catch
        {
            // Fallback to global 255.255.255.255 only
        }

        return endpoints;
    }
}
