
using System;
using System.Threading.Tasks;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;

namespace MAMO.Desktop.Services
{
    public class WindowsMobileHotspotService
    {
        private NetworkOperatorTetheringManager? _tetheringManager;

        private Task<NetworkOperatorTetheringManager?> TryResolveManagerAsync()
        {
            if (_tetheringManager is not null)
            {
                return Task.FromResult<NetworkOperatorTetheringManager?>(
                    _tetheringManager);
            }

            var profile = NetworkInformation.GetInternetConnectionProfile();

            if (profile is null)
            {
                return Task.FromResult<NetworkOperatorTetheringManager?>(
                    null);
            }

            _tetheringManager =
                NetworkOperatorTetheringManager.CreateFromConnectionProfile(
                    profile);

            return Task.FromResult<NetworkOperatorTetheringManager?>(
                _tetheringManager);
        }
    }
}
 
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
