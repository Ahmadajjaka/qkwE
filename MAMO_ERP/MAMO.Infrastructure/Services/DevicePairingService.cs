using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MAMO.Contracts.Devices;
using MAMO.Core.Entities;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Services;

public sealed class DevicePairingService : IDevicePairingService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly IPasswordHasher _passwordHasher;
    private readonly SqliteWriteCoordinator _writeCoordinator;

    public DevicePairingService(
        IDbContextFactory<MamoDbContext> contextFactory,
        IPasswordHasher passwordHasher,
        SqliteWriteCoordinator writeCoordinator)
    {
        _contextFactory = contextFactory;
        _passwordHasher = passwordHasher;
        _writeCoordinator = writeCoordinator;
    }

    public async Task<CreatePairingTokenResponse> GeneratePairingTokenAsync(
        Guid createdByUserId,
        string primaryServerUrl,
        IReadOnlyList<string> candidateUrls,
        CancellationToken ct = default)
    {
        var tokenCode = GenerateNumericCode(6);
        var tokenHash = ComputeSha256(tokenCode);
        var expiresAt = DateTime.UtcNow.AddMinutes(5);

        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var storeNameSetting = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "StoreName", ct);
            var storeName = storeNameSetting?.Value ?? "إدارة أحمد نوار المامو";

            db.DevicePairingTokens.Add(new DevicePairingToken
            {
                TokenCode = tokenCode,
                TokenHash = tokenHash,
                CreatedByUserId = createdByUserId,
                CreatedAtUtc = DateTime.UtcNow,
                ExpiresAtUtc = expiresAt,
                IsUsed = false
            });

            db.AuditLogs.Add(new AuditLog
            {
                UserId = createdByUserId,
                ActorName = "المدير",
                Action = "GENERATE_PAIRING_TOKEN",
                EntityName = nameof(DevicePairingToken),
                Details = "تم إنشاء رمز ربط مؤقت لجهاز Android (صالح لمدة 5 دقائق).",
                SourceDevice = "WindowsDesktop",
                OccurredAtUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);

            var qrPayload = JsonSerializer.Serialize(new
            {
                system = "MAMO_ERP",
                store = storeName,
                token = tokenCode,
                primaryUrl = primaryServerUrl,
                candidateUrls,
                expiresAtUtc = expiresAt
            });

            return new CreatePairingTokenResponse(
                tokenCode,
                expiresAt,
                qrPayload,
                primaryServerUrl,
                candidateUrls);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task<PairDeviceResponse> PairDeviceAsync(PairDeviceRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.TokenCode) ||
            string.IsNullOrWhiteSpace(request.DeviceIdentifier) ||
            string.IsNullOrWhiteSpace(request.DeviceName))
        {
            return new PairDeviceResponse(false, "بيانات ربط الجهاز غير مكتملة.", null, null, null);
        }

        var tokenHash = ComputeSha256(request.TokenCode.Trim());

        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var token = await db.DevicePairingTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);
            if (token is null)
            {
                return new PairDeviceResponse(false, "رمز الربط غير صحيح.", null, null, null);
            }

            if (token.IsUsed)
            {
                return new PairDeviceResponse(false, "تم استخدام رمز الربط هذا مسبقاً.", null, null, null);
            }

            if (token.ExpiresAtUtc < DateTime.UtcNow)
            {
                return new PairDeviceResponse(false, "انتهت صلاحية رمز الربط المؤقت.", null, null, null);
            }

            var rawSecret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
            var secretHash = _passwordHasher.HashSecret(rawSecret);

            var platform = Enum.TryParse<DevicePlatformType>(request.Platform, true, out var parsedPlatform)
                ? parsedPlatform
                : DevicePlatformType.AndroidPhone;

            var existing = await db.ConnectedDevices
                .FirstOrDefaultAsync(d => d.DeviceIdentifier == request.DeviceIdentifier.Trim(), ct);

            if (existing is null)
            {
                existing = new ConnectedDevice
                {
                    DeviceIdentifier = request.DeviceIdentifier.Trim(),
                    DeviceName = request.DeviceName.Trim(),
                    Platform = platform,
                    DeviceSecretHash = secretHash,
                    IsApproved = true,
                    IsRevoked = false,
                    Status = DeviceConnectionStatus.Connected,
                    PairedAtUtc = DateTime.UtcNow,
                    LastSeenAtUtc = DateTime.UtcNow
                };
                db.ConnectedDevices.Add(existing);
            }
            else
            {
                existing.DeviceName = request.DeviceName.Trim();
                existing.Platform = platform;
                existing.DeviceSecretHash = secretHash;
                existing.IsApproved = true;
                existing.IsRevoked = false;
                existing.Status = DeviceConnectionStatus.Connected;
                existing.LastSeenAtUtc = DateTime.UtcNow;
            }

            token.IsUsed = true;
            token.UsedByDeviceId = existing.Id;

            db.AuditLogs.Add(new AuditLog
            {
                ActorName = existing.DeviceName,
                Action = "DEVICE_PAIRED",
                EntityName = nameof(ConnectedDevice),
                EntityId = existing.Id.ToString(),
                Details = $"تم ربط الجهاز ({existing.DeviceName}) بنجاح.",
                SourceDevice = existing.DeviceIdentifier,
                OccurredAtUtc = DateTime.UtcNow
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return new PairDeviceResponse(true, null, existing.Id, rawSecret, null);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task<IReadOnlyList<DeviceDto>> GetDevicesAsync(CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        var list = await db.ConnectedDevices
            .AsNoTracking()
            .Include(d => d.AssignedUser)
            .OrderByDescending(d => d.LastSeenAtUtc)
            .ToListAsync(ct);

        return list.Select(d => new DeviceDto(
            d.Id,
            d.DeviceIdentifier,
            d.DeviceName,
            d.Platform.ToString(),
            d.AssignedUser?.DisplayName,
            TranslateDeviceStatus(d.Status),
            d.LastKnownIpAddress,
            d.IsApproved,
            d.IsRevoked,
            d.LastSeenAtUtc)).ToList();
    }

    public async Task SetDeviceApprovalAsync(Guid deviceId, bool approved, Guid actorUserId, CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var device = await db.ConnectedDevices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
            if (device is null) return;

            device.IsApproved = approved;
            if (approved) device.IsRevoked = false;

            db.AuditLogs.Add(new AuditLog
            {
                UserId = actorUserId,
                ActorName = "المدير",
                Action = approved ? "DEVICE_APPROVED" : "DEVICE_REJECTED",
                EntityName = nameof(ConnectedDevice),
                EntityId = device.Id.ToString(),
                Details = approved ? $"تم قبول الجهاز {device.DeviceName}." : $"تم رفض الجهاز {device.DeviceName}.",
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task RevokeDeviceAsync(Guid deviceId, Guid actorUserId, CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var device = await db.ConnectedDevices.FirstOrDefaultAsync(d => d.Id == deviceId, ct);
            if (device is null) return;

            device.IsRevoked = true;
            device.IsApproved = false;
            device.Status = DeviceConnectionStatus.Disconnected;
            device.ActiveSignalRConnectionId = null;

            db.AuditLogs.Add(new AuditLog
            {
                UserId = actorUserId,
                ActorName = "المدير",
                Action = "DEVICE_REVOKED",
                EntityName = nameof(ConnectedDevice),
                EntityId = device.Id.ToString(),
                Details = $"تم إلغاء صلاحية وفصل الجهاز {device.DeviceName}.",
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task MarkConnectedAsync(string deviceIdentifier, string? ipAddress, string? signalRConnectionId, CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var device = await db.ConnectedDevices.FirstOrDefaultAsync(d => d.DeviceIdentifier == deviceIdentifier, ct);
            if (device is null || device.IsRevoked) return;

            device.Status = DeviceConnectionStatus.Connected;
            device.LastKnownIpAddress = ipAddress ?? device.LastKnownIpAddress;
            device.ActiveSignalRConnectionId = signalRConnectionId ?? device.ActiveSignalRConnectionId;
            device.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task MarkReconnectingAsync(string signalRConnectionId, CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var device = await db.ConnectedDevices
                .FirstOrDefaultAsync(d => d.ActiveSignalRConnectionId == signalRConnectionId, ct);
            if (device is null) return;

            device.Status = DeviceConnectionStatus.Reconnecting;
            device.LastSeenAtUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task MarkDisconnectedAsync(string deviceIdentifier, CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var device = await db.ConnectedDevices.FirstOrDefaultAsync(d => d.DeviceIdentifier == deviceIdentifier, ct);
            if (device is null) return;

            device.Status = DeviceConnectionStatus.Disconnected;
            device.ActiveSignalRConnectionId = null;
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task RefreshStaleDeviceStatusesAsync(CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            var now = DateTime.UtcNow;
            var devices = await db.ConnectedDevices
                .Where(d => d.Status != DeviceConnectionStatus.Disconnected)
                .ToListAsync(ct);

            var changed = false;
            foreach (var d in devices)
            {
                var elapsed = now - d.LastSeenAtUtc;
                if (elapsed > TimeSpan.FromSeconds(60) && d.Status != DeviceConnectionStatus.Disconnected)
                {
                    d.Status = DeviceConnectionStatus.Disconnected;
                    d.ActiveSignalRConnectionId = null;
                    changed = true;
                }
                else if (elapsed > TimeSpan.FromSeconds(20) && d.Status == DeviceConnectionStatus.Connected)
                {
                    d.Status = DeviceConnectionStatus.Reconnecting;
                    changed = true;
                }
            }

            if (changed)
            {
                await db.SaveChangesAsync(ct);
            }
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }

    public async Task<bool> ValidateDeviceSecretAsync(string deviceIdentifier, string deviceSecret, CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        var device = await db.ConnectedDevices
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.DeviceIdentifier == deviceIdentifier, ct);

        if (device is null || device.IsRevoked || !device.IsApproved)
        {
            return false;
        }

        return _passwordHasher.VerifySecret(deviceSecret, device.DeviceSecretHash);
    }

    private static string TranslateDeviceStatus(DeviceConnectionStatus status) => status switch
    {
        DeviceConnectionStatus.Connected => "متصل",
        DeviceConnectionStatus.Reconnecting => "يعيد الاتصال",
        _ => "غير متصل"
    };

    private static string GenerateNumericCode(int length)
    {
        Span<byte> bytes = stackalloc byte[length];
        RandomNumberGenerator.Fill(bytes);
        var chars = new char[length];
        for (var i = 0; i < length; i++)
        {
            chars[i] = (char)('0' + (bytes[i] % 10));
        }
        return new string(chars);
    }

    private static string ComputeSha256(string input)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(hash);
    }
}
