using System.Runtime.InteropServices;
using MAMO.Contracts.Devices;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;


private Task<NetworkOperatorTetheringManager?> TryResolveManagerAsync()
{
    if (_tetheringManager is not null)
        return Task.FromResult<NetworkOperatorTetheringManager?>(_tetheringManager);

    var profile = NetworkInformation.GetInternetConnectionProfile();

    if (profile is null)
        return Task.FromResult<NetworkOperatorTetheringManager?>(null);

    _tetheringManager =
        NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);

    return Task.FromResult<NetworkOperatorTetheringManager?>(_tetheringManager);
}


using Windows.Networking.NetworkOperators;

namespace MAMO.Desktop.Services;

public sealed class WindowsMobileHotspotService : IMobileHotspotService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly INetworkInfoService _networkInfoService;
    private readonly ILocalServerController _serverController;
    private readonly IAuditService _auditService;
    private NetworkOperatorTetheringManager? _tetheringManager;

    public WindowsMobileHotspotService(
        IDbContextFactory<MamoDbContext> contextFactory,
        INetworkInfoService networkInfoService,
        ILocalServerController serverController,
        IAuditService auditService)
    {
        _contextFactory = contextFactory;
        _networkInfoService = networkInfoService;
        _serverController = serverController;
        _auditService = auditService;
    }

    public async Task<HotspotInfoDto> GetStatusAsync(CancellationToken ct = default)
    {
        var (ssid, passphrase) = await GetStoredCredentialsAsync(ct);
        var overview = _networkInfoService.GetNetworkOverview(_serverController.Port, _serverController.State);

        try
        {
            var manager = await TryResolveManagerAsync();
            if (manager is null)
            {
                return new HotspotInfoDto(
                    State: HotspotAvailabilityState.UnsupportedHardware.ToString(),
                    IsActive: false,
                    IsSupported: false,
                    Ssid: ssid,
                    Passphrase: passphrase,
                    HotspotIpv4Address: overview.HotspotIpAddress,
                    StatusMessage: "لم يتم العثور على محول Wi-Fi يدعم نقطة الاتصال على هذا الجهاز.",
                    FallbackGuidance: "يُرجى التحقق من تفعيل بطاقة Wi-Fi أو استخدام راوتر احتياطي لربط هواتف Android.");
            }

            var isOn = manager.TetheringOperationalState == TetheringOperationalState.On;
            var currentConfig = manager.GetCurrentAccessPointConfiguration();
            var effectiveSsid = string.IsNullOrWhiteSpace(currentConfig?.Ssid) ? ssid : currentConfig.Ssid;
            var effectivePass = string.IsNullOrWhiteSpace(currentConfig?.Passphrase) ? passphrase : currentConfig.Passphrase;

            return new HotspotInfoDto(
                State: isOn ? HotspotAvailabilityState.Active.ToString() : HotspotAvailabilityState.Inactive.ToString(),
                IsActive: isOn,
                IsSupported: true,
                Ssid: effectiveSsid,
                Passphrase: effectivePass,
                HotspotIpv4Address: overview.HotspotIpAddress ?? (isOn ? "192.168.137.1" : null),
                StatusMessage: isOn
                    ? "نقطة الاتصال الاحتياطية نشطة وتستقبل اتصالات هواتف Android على الشبكة المحلية."
                    : "نقطة الاتصال الاحتياطية متوقفة حالياً وجاهزة للتشغيل عند تعطل الراوتر.",
                FallbackGuidance: null);
        }
        catch (UnauthorizedAccessException)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.RequiresAdminOrPermission.ToString(),
                IsActive: false,
                IsSupported: false,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: overview.HotspotIpAddress,
                StatusMessage: "يتطلب التحكم في نقطة الاتصال صلاحيات المسؤول (Run as Administrator) أو إذن Windows للوصول إلى Wi-Fi.",
                FallbackGuidance: "شغّل MAMO ERP كمسؤول أو استخدم راوتر احتياطي لربط الهواتف.");
        }
        catch (COMException ex)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.UnsupportedHardware.ToString(),
                IsActive: false,
                IsSupported: false,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: overview.HotspotIpAddress,
                StatusMessage: $"تعذر الوصول إلى واجهة Windows Mobile Hotspot (رمز: 0x{ex.HResult:X8}).",
                FallbackGuidance: "قد لا يدعم محول Wi-Fi أو إصدار Windows الحالي نقطة الاتصال؛ يُنصح باستخدام راوتر احتياطي.");
        }
    }

    public async Task<HotspotInfoDto> StartHotspotAsync(string? customSsid = null, string? customPassphrase = null, CancellationToken ct = default)
    {
        var (storedSsid, storedPass) = await GetStoredCredentialsAsync(ct);
        var ssid = string.IsNullOrWhiteSpace(customSsid) ? storedSsid : customSsid.Trim();
        var passphrase = string.IsNullOrWhiteSpace(customPassphrase) ? storedPass : customPassphrase.Trim();

        if (passphrase.Length < 8)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.Failed.ToString(),
                IsActive: false,
                IsSupported: true,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: null,
                StatusMessage: "يجب أن تتكون كلمة مرور نقطة الاتصال من 8 أحرف على الأقل.",
                FallbackGuidance: null);
        }

        try
        {
            var manager = await TryResolveManagerAsync();
            if (manager is null)
            {
                return new HotspotInfoDto(
                    State: HotspotAvailabilityState.UnsupportedHardware.ToString(),
                    IsActive: false,
                    IsSupported: false,
                    Ssid: ssid,
                    Passphrase: passphrase,
                    HotspotIpv4Address: null,
                    StatusMessage: "لا يوجد محول Wi-Fi متاح يدعم إنشاء نقطة اتصال احتياطية.",
                    FallbackGuidance: "تأكد من تشغيل بطاقة Wi-Fi أو استخدم راوتراً احتياطياً لربط أجهزة Android.");
            }

            var config = new NetworkOperatorTetheringAccessPointConfiguration
            {
                Ssid = ssid,
                Passphrase = passphrase,
                Band = TetheringWiFiBand.Auto
            };

            await manager.ConfigureAccessPointAsync(config);
            var startResult = await manager.StartTetheringAsync();

            if (startResult.Status != TetheringOperationStatus.Success)
            {
                return new HotspotInfoDto(
                    State: HotspotAvailabilityState.Failed.ToString(),
                    IsActive: false,
                    IsSupported: true,
                    Ssid: ssid,
                    Passphrase: passphrase,
                    HotspotIpv4Address: null,
                    StatusMessage: $"لم ينجح تشغيل نقطة الاتصال الاحتياطية (الحالة الفعلية: {startResult.Status}).",
                    FallbackGuidance: "تحقق من إعدادات Windows Mobile Hotspot أو صلاحيات المسؤول، أو استخدم راوتر احتياطي.");
            }

            // Persist credentials only if updated
            await SaveCredentialsAsync(ssid, passphrase, ct);

            // Allow Windows ICS a brief moment to assign 192.168.137.1
            await Task.Delay(750, ct);
            var overview = _networkInfoService.GetNetworkOverview(_serverController.Port, _serverController.State);
            var hotspotIp = overview.HotspotIpAddress ?? "192.168.137.1";

            await _auditService.RecordAsync(
                null,
                "المدير",
                "HOTSPOT_STARTED",
                "WindowsMobileHotspot",
                ssid,
                $"تم تفعيل نقطة الاتصال الاحتياطية ({ssid}) على العنوان {hotspotIp}.",
                ct: ct);

            return new HotspotInfoDto(
                State: HotspotAvailabilityState.Active.ToString(),
                IsActive: true,
                IsSupported: true,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: hotspotIp,
                StatusMessage: "تم تشغيل نقطة الاتصال الاحتياطية بنجاح دون الحاجة إلى إنترنت.",
                FallbackGuidance: null);
        }
        catch (UnauthorizedAccessException)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.RequiresAdminOrPermission.ToString(),
                IsActive: false,
                IsSupported: false,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: null,
                StatusMessage: "رفض نظام Windows تشغيل نقطة الاتصال لعدم توفر صلاحية المسؤول أو إذن المحول.",
                FallbackGuidance: "أعد تشغيل البرنامج بصلاحيات المسؤول أو استخدم راوتراً احتياطياً.");
        }
        catch (Exception ex)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.Failed.ToString(),
                IsActive: false,
                IsSupported: false,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: null,
                StatusMessage: $"فشل تشغيل نقطة الاتصال الاحتياطية: {ex.Message}",
                FallbackGuidance: "إذا استمرت المشكلة، قد لا يدعم محول Wi-Fi البث المحلي؛ يُقترح استخدام راوتر احتياطي.");
        }
    }

    public async Task<HotspotInfoDto> StopHotspotAsync(CancellationToken ct = default)
    {
        var (ssid, passphrase) = await GetStoredCredentialsAsync(ct);
        try
        {
            var manager = await TryResolveManagerAsync();
            if (manager is null)
            {
                return await GetStatusAsync(ct);
            }

            if (manager.TetheringOperationalState == TetheringOperationalState.On)
            {
                var stopResult = await manager.StopTetheringAsync();
                if (stopResult.Status != TetheringOperationStatus.Success)
                {
                    return new HotspotInfoDto(
                        State: HotspotAvailabilityState.Failed.ToString(),
                        IsActive: true,
                        IsSupported: true,
                        Ssid: ssid,
                        Passphrase: passphrase,
                        HotspotIpv4Address: "192.168.137.1",
                        StatusMessage: $"تعذر إيقاف نقطة الاتصال (الحالة: {stopResult.Status}).",
                        FallbackGuidance: null);
                }

                await _auditService.RecordAsync(
                    null,
                    "المدير",
                    "HOTSPOT_STOPPED",
                    "WindowsMobileHotspot",
                    ssid,
                    "تم إيقاف نقطة الاتصال الاحتياطية.",
                    ct: ct);
            }

            return await GetStatusAsync(ct);
        }
        catch (Exception ex)
        {
            return new HotspotInfoDto(
                State: HotspotAvailabilityState.Failed.ToString(),
                IsActive: false,
                IsSupported: false,
                Ssid: ssid,
                Passphrase: passphrase,
                HotspotIpv4Address: null,
                StatusMessage: $"خطأ أثناء إيقاف نقطة الاتصال: {ex.Message}",
                FallbackGuidance: null);
        }
    }

    private async Task<NetworkOperatorTetheringManager?> TryResolveManagerAsync()
    {
        if (_tetheringManager is not null)
        {
            return _tetheringManager;
        }

        var access = await WiFiAdapter.RequestAccessAsync();
        if (access != WiFiAccessStatus.Allowed)
        {
            throw new UnauthorizedAccessException("Wi-Fi access denied by Windows privacy settings.");
        }

        var adapters = await WiFiAdapter.FindAllAsync();
        if (adapters.Count == 0)
        {
            return null;
        }

        _tetheringManager = NetworkOperatorTetheringManager.CreateFromWiFiAdapter(adapters[0]);
        return _tetheringManager;
    }

    private async Task<(string Ssid, string Passphrase)> GetStoredCredentialsAsync(CancellationToken ct)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        var ssid = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "HotspotSsid", ct);
        var pass = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "HotspotPassphrase", ct);
        return (ssid?.Value ?? "MAMO_ERP_BACKUP", pass?.Value ?? "MamoErp2026!");
    }

    private async Task SaveCredentialsAsync(string ssid, string passphrase, CancellationToken ct)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        var ssidEntity = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == "HotspotSsid", ct);
        if (ssidEntity is not null)
        {
            ssidEntity.Value = ssid;
            ssidEntity.UpdatedAtUtc = DateTime.UtcNow;
        }

        var passEntity = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == "HotspotPassphrase", ct);
        if (passEntity is not null)
        {
            passEntity.Value = passphrase;
            passEntity.UpdatedAtUtc = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
    }
}
