using MAMO.Contracts.Auth;
using MAMO.Contracts.Dashboard;
using MAMO.Contracts.Devices;
using MAMO.Contracts.Sync;
using MAMO.Core.Entities;
using MAMO.Core.Enums;

namespace MAMO.Core.Interfaces;

public interface IPasswordHasher
{
    string HashSecret(string secret);
    bool VerifySecret(string secret, string storedHash);
}

public interface IAuthService
{
    Task<bool> AnyUserExistsAsync(CancellationToken ct = default);
    Task<User> CreateFirstAdminAsync(SetupFirstAdminRequest request, CancellationToken ct = default);
    Task<User?> ValidateCredentialsAsync(LoginRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<PermissionModule>> GetUserModulesAsync(Guid userId, CancellationToken ct = default);
}

public interface IDashboardQueryService
{
    Task<DashboardSummaryDto> GetSummaryAsync(
        LocalServerState serverState,
        string activeServerUrl,
        CancellationToken ct = default);
}

public interface IDevicePairingService
{
    Task<CreatePairingTokenResponse> GeneratePairingTokenAsync(
        Guid createdByUserId,
        string primaryServerUrl,
        IReadOnlyList<string> candidateUrls,
        CancellationToken ct = default);

    Task<PairDeviceResponse> PairDeviceAsync(PairDeviceRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(CancellationToken ct = default);
    Task SetDeviceApprovalAsync(Guid deviceId, bool approved, Guid actorUserId, CancellationToken ct = default);
    Task RevokeDeviceAsync(Guid deviceId, Guid actorUserId, CancellationToken ct = default);
    Task MarkConnectedAsync(string deviceIdentifier, string? ipAddress, string? signalRConnectionId, CancellationToken ct = default);
    Task MarkReconnectingAsync(string signalRConnectionId, CancellationToken ct = default);
    Task MarkDisconnectedAsync(string deviceIdentifier, CancellationToken ct = default);
    Task RefreshStaleDeviceStatusesAsync(CancellationToken ct = default);
    Task<bool> ValidateDeviceSecretAsync(string deviceIdentifier, string deviceSecret, CancellationToken ct = default);
}

public interface IIdempotencyService
{
    Task<OperationReceiptDto> ExecuteOnceAsync(
        string operationId,
        string operationType,
        string? deviceIdentifier,
        Func<CancellationToken, Task<string>> action,
        CancellationToken ct = default);
}

public interface IAuditService
{
    Task RecordAsync(
        Guid? userId,
        string actorName,
        string action,
        string entityName,
        string? entityId,
        string details,
        string? sourceDevice = "WindowsDesktop",
        CancellationToken ct = default);
}

public interface INetworkInfoService
{
    NetworkOverviewDto GetNetworkOverview(int serverPort, LocalServerState serverState);
    IReadOnlyList<string> GetCandidateServerUrls(int serverPort);
}

public interface IMobileHotspotService
{
    Task<HotspotInfoDto> GetStatusAsync(CancellationToken ct = default);
    Task<HotspotInfoDto> StartHotspotAsync(string? customSsid = null, string? customPassphrase = null, CancellationToken ct = default);
    Task<HotspotInfoDto> StopHotspotAsync(CancellationToken ct = default);
}

public interface ILocalServerController
{
    LocalServerState State { get; }
    int Port { get; }
    string ServerId { get; }
    event EventHandler<LocalServerState>? StateChanged;
    Task StartAsync(CancellationToken ct = default);
    Task StopAsync(CancellationToken ct = default);
}

public interface IRealtimeBroadcaster
{
    Task BroadcastDashboardRefreshAsync(string reason, CancellationToken ct = default);
    Task BroadcastDevicesUpdatedAsync(CancellationToken ct = default);
}
