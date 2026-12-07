using MAMO.Core.Interfaces;
using Microsoft.Extensions.Hosting;

namespace MAMO.Server.Services;

public sealed class DeviceWatchdogService : BackgroundService
{
    private readonly IDevicePairingService _deviceService;
    private readonly IRealtimeBroadcaster _broadcaster;

    public DeviceWatchdogService(IDevicePairingService deviceService, IRealtimeBroadcaster broadcaster)
    {
        _deviceService = deviceService;
        _broadcaster = broadcaster;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await _deviceService.RefreshStaleDeviceStatusesAsync(stoppingToken);
                await _broadcaster.BroadcastDevicesUpdatedAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch
            {
                // Keep watchdog alive
            }

            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
        }
    }
}
