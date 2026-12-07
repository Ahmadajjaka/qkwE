namespace MAMO.Contracts.Auth;

public sealed record SetupFirstAdminRequest(
    string Username,
    string DisplayName,
    string Password,
    string? Pin);

public sealed record LoginRequest(
    string Username,
    string Secret,
    bool IsPinLogin = false,
    string? DeviceIdentifier = null,
    string? DeviceName = null);

public sealed record UserProfileDto(
    Guid Id,
    string Username,
    string DisplayName,
    string Role,
    IReadOnlyList<string> Modules);

public sealed record LoginResponse(
    bool Success,
    string? ErrorMessage,
    string? AccessToken,
    UserProfileDto? User);

public sealed record SystemBootstrapStatusDto(
    bool RequiresFirstAdminSetup,
    string StoreTitle,
    string DatabasePath,
    int ServerPort);
