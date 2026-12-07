namespace MAMO.Contracts.Devices;

public sealed record DeviceDto(
    Guid Id,
    string DeviceIdentifier,
    string DeviceName,
    string Platform,
    string? AssignedEmployeeName,
    string Status,
    string? LastKnownIpAddress,
    bool IsApproved,
    bool IsRevoked,
    DateTime LastSeenAtUtc);

public sealed record CreatePairingTokenResponse(
    string TokenCode,
    DateTime ExpiresAtUtc,
    string QrPayloadJson,
    string PrimaryServerUrl,
    IReadOnlyList<string> CandidateServerUrls);

public sealed record PairDeviceRequest(
    string TokenCode,
    string DeviceIdentifier,
    string DeviceName,
    string Platform = "AndroidPhone");

public sealed record PairDeviceResponse(
    bool Success,
    string? ErrorMessage,
    Guid? DeviceId,
    string? DeviceSecret,
    string? ServerUrl);

public sealed record HeartbeatRequest(
    string DeviceIdentifier,
    string? IpAddress,
    string? SignalRConnectionId);

public sealed record NetworkOverviewDto(
    bool HasPrimaryNetworkConnection,
    string PrimaryNetworkSummary,
    IReadOnlyList<string> LocalIpv4Addresses,
    int ServerPort,
    string ServerState,
    string? HotspotIpAddress);

public sealed record HotspotInfoDto(
    string State,
    bool IsActive,
    bool IsSupported,
    string Ssid,
    string Passphrase,
    string? HotspotIpv4Address,
    string StatusMessage,
    string? FallbackGuidance);

public sealed record ServerDiscoveryAnnouncement(
    string ServiceName,
    string StoreName,
    string ServerId,
    int ApiPort,
    IReadOnlyList<string> CandidateBaseUrls,
    bool HotspotActive,
    DateTime TimestampUtc);
