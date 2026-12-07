using MAMO.Core.Interfaces;
using MAMO.Server.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace MAMO.Server.Services;

public sealed class SignalRRealtimeBroadcaster : IRealtimeBroadcaster
{
    private readonly Func<IHubContext<ErpHub>?> _hubAccessor;

    public SignalRRealtimeBroadcaster(Func<IHubContext<ErpHub>?> hubAccessor)
    {
        _hubAccessor = hubAccessor;
    }

    public async Task BroadcastDashboardRefreshAsync(string reason, CancellationToken ct = default)
    {
        var hub = _hubAccessor();
        if (hub is null) return;
        await hub.Clients.All.SendAsync("DashboardRefresh", reason, ct);
    }

    public async Task BroadcastDevicesUpdatedAsync(CancellationToken ct = default)
    {
        var hub = _hubAccessor();
        if (hub is null) return;
        await hub.Clients.All.SendAsync("DevicesUpdated", DateTime.UtcNow, ct);
    }
}
