using System.Windows;
using System.Windows.Threading;
using MAMO.Contracts.Auth;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;

namespace MAMO.Desktop.ViewModels;

public enum AppScreenStage
{
    Splash = 0,
    FirstAdminSetup = 1,
    Login = 2,
    Shell = 3
}

public enum ShellTab
{
    Dashboard = 0,
    Devices = 1,
    NetworkSettings = 2,
    Roadmap = 3
}

public sealed class MainWindowViewModel : ObservableObject
{
    private readonly DatabaseInitializer _dbInitializer;
    private readonly IAuthService _authService;
    private readonly ILocalServerController _serverController;
    private readonly INetworkInfoService _networkInfoService;
    private readonly DispatcherTimer _autoRefreshTimer;

    private AppScreenStage _stage = AppScreenStage.Splash;
    private ShellTab _activeTab = ShellTab.Dashboard;
    private UserProfileDto? _currentUser;
    private string _headerServerStatus = "جاري التشغيل...";
    private string _headerServerAddress = "—";

    public MainWindowViewModel(
        DatabaseInitializer dbInitializer,
        IAuthService authService,
        ILocalServerController serverController,
        INetworkInfoService networkInfoService,
        IDashboardQueryService dashboardService,
        IDevicePairingService deviceService,
        IMobileHotspotService hotspotService,
        IRealtimeBroadcaster broadcaster,
        AppDataPaths paths)
    {
        _dbInitializer = dbInitializer;
        _authService = authService;
        _serverController = serverController;
        _networkInfoService = networkInfoService;

        Splash = new SplashViewModel();
        FirstAdminSetup = new FirstAdminSetupViewModel(authService, OnAuthenticated);
        Login = new LoginViewModel(authService, OnAuthenticated);
        Dashboard = new DashboardViewModel(dashboardService, serverController, networkInfoService);
        Devices = new DevicesViewModel(deviceService, serverController, networkInfoService, broadcaster);
        NetworkSettings = new NetworkSettingsViewModel(serverController, networkInfoService, hotspotService, paths);

        NavigateCommand = new RelayCommand(p =>
        {
            if (p is ShellTab tab)
            {
                ActiveTab = tab;
                _ = RefreshActiveTabAsync();
            }
        });

        LogoutCommand = new RelayCommand(_ =>
        {
            CurrentUser = null;
            Login.Secret = string.Empty;
            Login.ErrorMessage = null;
            Stage = AppScreenStage.Login;
        });

        _serverController.StateChanged += (_, _) => UpdateHeaderServerStatus();

        _autoRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _autoRefreshTimer.Tick += async (_, _) =>
        {
            if (Stage == AppScreenStage.Shell)
            {
                await RefreshActiveTabAsync();
            }
        };
    }

    public SplashViewModel Splash { get; }
    public FirstAdminSetupViewModel FirstAdminSetup { get; }
    public LoginViewModel Login { get; }
    public DashboardViewModel Dashboard { get; }
    public DevicesViewModel Devices { get; }
    public NetworkSettingsViewModel NetworkSettings { get; }

    public AppScreenStage Stage { get => _stage; private set => SetProperty(ref _stage, value); }
    public ShellTab ActiveTab { get => _activeTab; private set => SetProperty(ref _activeTab, value); }
    public UserProfileDto? CurrentUser { get => _currentUser; private set { if (SetProperty(ref _currentUser, value)) OnPropertyChanged(nameof(IsMainAdmin)); } }
    public bool IsMainAdmin => string.Equals(CurrentUser?.Role, nameof(UserRole.MainAdmin), StringComparison.Ordinal);

    public string HeaderServerStatus { get => _headerServerStatus; private set => SetProperty(ref _headerServerStatus, value); }
    public string HeaderServerAddress { get => _headerServerAddress; private set => SetProperty(ref _headerServerAddress, value); }

    public RelayCommand NavigateCommand { get; }
    public RelayCommand LogoutCommand { get; }

    public async Task BootAsync()
    {
        try
        {
            var requiresFirstAdmin = await Splash.InitializeSystemAsync(_dbInitializer, _authService, _serverController);
            UpdateHeaderServerStatus();
            Stage = requiresFirstAdmin ? AppScreenStage.FirstAdminSetup : AppScreenStage.Login;
        }
        catch (Exception ex)
        {
            Splash.StatusMessage = $"فشل تشغيل النواة المركزية: {ex.Message}";
        }
    }

    private void OnAuthenticated(UserProfileDto user)
    {
        CurrentUser = user;
        ActiveTab = ShellTab.Dashboard;
        Stage = AppScreenStage.Shell;
        UpdateHeaderServerStatus();
        _autoRefreshTimer.Start();
        _ = RefreshActiveTabAsync();
    }

    private async Task RefreshActiveTabAsync()
    {
        UpdateHeaderServerStatus();
        switch (ActiveTab)
        {
            case ShellTab.Dashboard:
                await Dashboard.LoadAsync();
                break;
            case ShellTab.Devices:
                await Devices.LoadDevicesAsync();
                break;
            case ShellTab.NetworkSettings:
                await NetworkSettings.LoadAsync();
                break;
        }
    }

    private void UpdateHeaderServerStatus()
    {
        var urls = _networkInfoService.GetCandidateServerUrls(_serverController.Port);
        HeaderServerAddress = urls.FirstOrDefault() ?? $"http://127.0.0.1:{_serverController.Port}";
        HeaderServerStatus = _serverController.State switch
        {
            LocalServerState.Running => "الخادم المركزي يعمل",
            LocalServerState.Starting => "جاري تشغيل الخادم",
            LocalServerState.Faulted => "تعطل الخادم المحلي",
            _ => "الخادم متوقف"
        };
    }
}
