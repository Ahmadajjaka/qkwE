using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using MAMO.Contracts.Auth;
using MAMO.Contracts.Dashboard;
using MAMO.Contracts.Devices;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using QRCoder;

namespace MAMO.Desktop.ViewModels;

public sealed class DashboardViewModel : ObservableObject
{
    private readonly IDashboardQueryService _dashboardService;
    private readonly ILocalServerController _serverController;
    private readonly INetworkInfoService _networkInfoService;

    private DashboardSummaryDto? _summary;
    private bool _isLoading;

    public DashboardViewModel(
        IDashboardQueryService dashboardService,
        ILocalServerController serverController,
        INetworkInfoService networkInfoService)
    {
        _dashboardService = dashboardService;
        _serverController = serverController;
        _networkInfoService = networkInfoService;
        RefreshCommand = new AsyncRelayCommand(_ => LoadAsync());
    }

    public DashboardSummaryDto? Summary
    {
        get => _summary;
        private set => SetProperty(ref _summary, value);
    }

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public AsyncRelayCommand RefreshCommand { get; }

    public async Task LoadAsync()
    {
        IsLoading = true;
        try
        {
            var urls = _networkInfoService.GetCandidateServerUrls(_serverController.Port);
            Summary = await _dashboardService.GetSummaryAsync(_serverController.State, urls[0]);
        }
        finally
        {
            IsLoading = false;
        }
    }
}

public sealed class DevicesViewModel : ObservableObject
{
    private readonly IDevicePairingService _deviceService;
    private readonly ILocalServerController _serverController;
    private readonly INetworkInfoService _networkInfoService;
    private readonly IRealtimeBroadcaster _broadcaster;

    private string? _pairingTokenCode;
    private DateTime? _pairingExpiresAtUtc;
    private string? _primaryServerUrl;
    private BitmapImage? _qrImage;
    private string? _statusFeedback;

    public DevicesViewModel(
        IDevicePairingService deviceService,
        ILocalServerController serverController,
        INetworkInfoService networkInfoService,
        IRealtimeBroadcaster broadcaster)
    {
        _deviceService = deviceService;
        _serverController = serverController;
        _networkInfoService = networkInfoService;
        _broadcaster = broadcaster;

        RefreshDevicesCommand = new AsyncRelayCommand(_ => LoadDevicesAsync());
        GeneratePairingCommand = new AsyncRelayCommand(p => GeneratePairingAsync(p as UserProfileDto));
        RevokeDeviceCommand = new AsyncRelayCommand(p => RevokeAsync(p as DeviceDto));
        ToggleApprovalCommand = new AsyncRelayCommand(p => ToggleApprovalAsync(p as DeviceDto));
    }

    public ObservableCollection<DeviceDto> Devices { get; } = new();

    public string? PairingTokenCode { get => _pairingTokenCode; private set => SetProperty(ref _pairingTokenCode, value); }
    public DateTime? PairingExpiresAtUtc { get => _pairingExpiresAtUtc; private set => SetProperty(ref _pairingExpiresAtUtc, value); }
    public string? PrimaryServerUrl { get => _primaryServerUrl; private set => SetProperty(ref _primaryServerUrl, value); }
    public BitmapImage? QrImage { get => _qrImage; private set => SetProperty(ref _qrImage, value); }
    public string? StatusFeedback { get => _statusFeedback; private set => SetProperty(ref _statusFeedback, value); }

    public AsyncRelayCommand RefreshDevicesCommand { get; }
    public AsyncRelayCommand GeneratePairingCommand { get; }
    public AsyncRelayCommand RevokeDeviceCommand { get; }
    public AsyncRelayCommand ToggleApprovalCommand { get; }

    public async Task LoadDevicesAsync()
    {
        await _deviceService.RefreshStaleDeviceStatusesAsync();
        var list = await _deviceService.GetDevicesAsync();
        Devices.Clear();
        foreach (var item in list)
        {
            Devices.Add(item);
        }
    }

    private async Task GeneratePairingAsync(UserProfileDto? currentUser)
    {
        if (currentUser is null) return;
        var candidateUrls = _networkInfoService.GetCandidateServerUrls(_serverController.Port);
        var response = await _deviceService.GeneratePairingTokenAsync(
            currentUser.Id,
            candidateUrls[0],
            candidateUrls);

        PairingTokenCode = response.TokenCode;
        PairingExpiresAtUtc = response.ExpiresAtUtc;
        PrimaryServerUrl = response.PrimaryServerUrl;

        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(response.QrPayloadJson, QRCodeGenerator.ECCLevel.M);
        var pngQr = new PngByteQRCode(data);
        var bytes = pngQr.GetGraphic(10);

        var bitmap = new BitmapImage();
        using var ms = new MemoryStream(bytes);
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = ms;
        bitmap.EndInit();
        bitmap.Freeze();
        QrImage = bitmap;

        StatusFeedback = "تم إنشاء رمز QR ورمز ربط مؤقت صالح لمدة 5 دقائق.";
    }

    private async Task ToggleApprovalAsync(DeviceDto? device)
    {
        if (device is null) return;
        await _deviceService.SetDeviceApprovalAsync(device.Id, !device.IsApproved, Guid.Empty);
        await _broadcaster.BroadcastDevicesUpdatedAsync();
        await LoadDevicesAsync();
    }

    private async Task RevokeAsync(DeviceDto? device)
    {
        if (device is null) return;
        await _deviceService.RevokeDeviceAsync(device.Id, Guid.Empty);
        await _broadcaster.BroadcastDevicesUpdatedAsync();
        await LoadDevicesAsync();
        StatusFeedback = $"تم فصل وإلغاء صلاحية الجهاز: {device.DeviceName}";
    }
}

public sealed class NetworkSettingsViewModel : ObservableObject
{
    private readonly ILocalServerController _serverController;
    private readonly INetworkInfoService _networkInfoService;
    private readonly IMobileHotspotService _hotspotService;
    private readonly AppDataPaths _paths;

    private NetworkOverviewDto? _networkOverview;
    private HotspotInfoDto? _hotspotInfo;
    private bool _isPasswordVisible;
    private bool _isBusy;
    private string _customSsid = "MAMO_ERP_BACKUP";
    private string _customPassphrase = string.Empty;
    private string? _actionNotice;

    public NetworkSettingsViewModel(
        ILocalServerController serverController,
        INetworkInfoService networkInfoService,
        IMobileHotspotService hotspotService,
        AppDataPaths paths)
    {
        _serverController = serverController;
        _networkInfoService = networkInfoService;
        _hotspotService = hotspotService;
        _paths = paths;

        RefreshCommand = new AsyncRelayCommand(_ => LoadAsync());
        ToggleServerCommand = new AsyncRelayCommand(_ => ToggleServerAsync(), _ => !IsBusy);
        StartHotspotCommand = new AsyncRelayCommand(_ => StartHotspotAsync(), _ => !IsBusy);
        StopHotspotCommand = new AsyncRelayCommand(_ => StopHotspotAsync(), _ => !IsBusy);
        TogglePasswordVisibilityCommand = new RelayCommand(_ =>
        {
            IsPasswordVisible = !IsPasswordVisible;
            OnPropertyChanged(nameof(DisplayedPassphrase));
        });
        CopyCredentialsCommand = new RelayCommand(_ => CopyCredentials());
    }

    public NetworkOverviewDto? NetworkOverview { get => _networkOverview; private set => SetProperty(ref _networkOverview, value); }
    public HotspotInfoDto? HotspotInfo { get => _hotspotInfo; private set { if (SetProperty(ref _hotspotInfo, value)) OnPropertyChanged(nameof(DisplayedPassphrase)); } }
    public bool IsPasswordVisible { get => _isPasswordVisible; set { if (SetProperty(ref _isPasswordVisible, value)) OnPropertyChanged(nameof(DisplayedPassphrase)); } }
    public bool IsBusy { get => _isBusy; private set => SetProperty(ref _isBusy, value); }
    public string CustomSsid { get => _customSsid; set => SetProperty(ref _customSsid, value); }
    public string CustomPassphrase { get => _customPassphrase; set => SetProperty(ref _customPassphrase, value); }
    public string? ActionNotice { get => _actionNotice; private set => SetProperty(ref _actionNotice, value); }
    public string DatabasePath => _paths.DatabaseFilePath;

    public string DisplayedPassphrase
    {
        get
        {
            var pass = HotspotInfo?.Passphrase ?? string.Empty;
            if (string.IsNullOrEmpty(pass)) return "—";
            return IsPasswordVisible ? pass : new string('•', pass.Length);
        }
    }

    public AsyncRelayCommand RefreshCommand { get; }
    public AsyncRelayCommand ToggleServerCommand { get; }
    public AsyncRelayCommand StartHotspotCommand { get; }
    public AsyncRelayCommand StopHotspotCommand { get; }
    public RelayCommand TogglePasswordVisibilityCommand { get; }
    public RelayCommand CopyCredentialsCommand { get; }

    public async Task LoadAsync()
    {
        NetworkOverview = _networkInfoService.GetNetworkOverview(_serverController.Port, _serverController.State);
        HotspotInfo = await _hotspotService.GetStatusAsync();
        if (!string.IsNullOrWhiteSpace(HotspotInfo.Ssid))
        {
            CustomSsid = HotspotInfo.Ssid;
        }
        if (string.IsNullOrWhiteSpace(CustomPassphrase) && !string.IsNullOrWhiteSpace(HotspotInfo.Passphrase))
        {
            CustomPassphrase = HotspotInfo.Passphrase;
        }
    }

    private async Task ToggleServerAsync()
    {
        IsBusy = true;
        ActionNotice = null;
        try
        {
            if (_serverController.State == LocalServerState.Running)
            {
                await _serverController.StopAsync();
                ActionNotice = "تم إيقاف الخادم المحلي.";
            }
            else
            {
                await _serverController.StartAsync();
                ActionNotice = "تم تشغيل الخادم المحلي بنجاح.";
            }
            await LoadAsync();
        }
        catch (Exception ex)
        {
            ActionNotice = $"تعذر تغيير حالة الخادم: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task StartHotspotAsync()
    {
        IsBusy = true;
        ActionNotice = null;
        try
        {
            HotspotInfo = await _hotspotService.StartHotspotAsync(CustomSsid, CustomPassphrase);
            NetworkOverview = _networkInfoService.GetNetworkOverview(_serverController.Port, _serverController.State);
            ActionNotice = HotspotInfo.StatusMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task StopHotspotAsync()
    {
        IsBusy = true;
        ActionNotice = null;
        try
        {
            HotspotInfo = await _hotspotService.StopHotspotAsync();
            NetworkOverview = _networkInfoService.GetNetworkOverview(_serverController.Port, _serverController.State);
            ActionNotice = HotspotInfo.StatusMessage;
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void CopyCredentials()
    {
        if (HotspotInfo is null) return;
        var text = $"SSID: {HotspotInfo.Ssid}\nPassword: {HotspotInfo.Passphrase}\nServer: http://{HotspotInfo.HotspotIpv4Address ?? "192.168.137.1"}:{_serverController.Port}";
        Clipboard.SetText(text);
        ActionNotice = "تم نسخ بيانات الشبكة الاحتياطية وعنوان الخادم إلى الحافظة.";
    }
}
