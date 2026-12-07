using MAMO.Core.Enums;

namespace MAMO.Core.Entities;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Username { get; set; }
    public required string DisplayName { get; set; }
    public required string PasswordHash { get; set; }
    public string? PinHash { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }

    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}

public sealed class RolePermission
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public PermissionModule Module { get; set; }
    public bool CanView { get; set; }
    public bool CanCreate { get; set; }
    public bool CanEdit { get; set; }
    public bool CanReverse { get; set; }

    public User User { get; set; } = null!;
}

public sealed class ConnectedDevice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string DeviceIdentifier { get; set; }
    public required string DeviceName { get; set; }
    public DevicePlatformType Platform { get; set; } = DevicePlatformType.AndroidPhone;
    public Guid? AssignedUserId { get; set; }
    public required string DeviceSecretHash { get; set; }
    public bool IsApproved { get; set; }
    public bool IsRevoked { get; set; }
    public DeviceConnectionStatus Status { get; set; } = DeviceConnectionStatus.Disconnected;
    public string? LastKnownIpAddress { get; set; }
    public string? ActiveSignalRConnectionId { get; set; }
    public DateTime PairedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAtUtc { get; set; } = DateTime.UtcNow;

    public User? AssignedUser { get; set; }
}

public sealed class DevicePairingToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string TokenCode { get; set; }
    public required string TokenHash { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAtUtc { get; set; }
    public bool IsUsed { get; set; }
    public Guid? UsedByDeviceId { get; set; }
}

public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string EntityName { get; set; } = string.Empty;
    public string? EntityId { get; set; }
    public string Details { get; set; } = string.Empty;
    public string? SourceDevice { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class ProcessedOperation
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string OperationId { get; set; }
    public required string OperationType { get; set; }
    public string? DeviceIdentifier { get; set; }
    public string ResultJson { get; set; } = "{}";
    public DateTime ProcessedAtUtc { get; set; } = DateTime.UtcNow;
}
