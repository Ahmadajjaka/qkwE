using MAMO.Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace MAMO.Server.Hubs;

[Authorize]
public sealed class ErpHub : Hub
{
    private readonly IDevicePairingService _deviceService;

    public ErpHub(IDevicePairingService deviceService)
    {
        _deviceService = deviceService;
    }

    public override async Task OnConnectedAsync()
    {
        var httpContext = Context.GetHttpContext();
        var deviceId = httpContext?.Request.Query["deviceId"].FirstOrDefault()
                       ?? Context.User?.FindFirst("device_id")?.Value;
        var remoteIp = httpContext?.Connection.RemoteIpAddress?.ToString();

        if (!string.IsNullOrWhiteSpace(deviceId))
        {
            await _deviceService.MarkConnectedAsync(deviceId, remoteIp, Context.ConnectionId);
            await Clients.All.SendAsync("DevicesUpdated", DateTime.UtcNow);
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        await _deviceService.MarkReconnectingAsync(Context.ConnectionId);
        await Clients.All.SendAsync("DevicesUpdated", DateTime.UtcNow);
        await base.OnDisconnectedAsync(exception);
    }

    public async Task SendHeartbeat(string deviceIdentifier)
    {
        if (string.IsNullOrWhiteSpace(deviceIdentifier))
        {
            return;
        }

        var remoteIp = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString();
        await _deviceService.MarkConnectedAsync(deviceIdentifier, remoteIp, Context.ConnectionId);
        await Clients.All.SendAsync("DevicesUpdated", DateTime.UtcNow);
    }
}
