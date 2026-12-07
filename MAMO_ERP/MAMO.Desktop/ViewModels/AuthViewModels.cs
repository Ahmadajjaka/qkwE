using MAMO.Contracts.Auth;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;

namespace MAMO.Desktop.ViewModels;

public sealed class SplashViewModel : ObservableObject
{
    private string _statusMessage = "جاري تهيئة النظام المركزي وقاعدة البيانات...";
    private double _progressValue = 15;

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public double ProgressValue
    {
        get => _progressValue;
        set => SetProperty(ref _progressValue, value);
    }

    public async Task<bool> InitializeSystemAsync(
        DatabaseInitializer dbInitializer,
        IAuthService authService,
        ILocalServerController serverController)
    {
        StatusMessage = "جاري إنشاء مجلدات البيانات المستقلة وتهيئة SQLite (WAL)...";
        ProgressValue = 35;
        await dbInitializer.InitializeAsync();

        StatusMessage = "جاري تشغيل خادم API المحلي وخدمة SignalR...";
        ProgressValue = 70;
        await serverController.StartAsync();

        StatusMessage = "جاري التحقق من بيانات المدير والصلاحيات...";
        ProgressValue = 95;
        var hasUsers = await authService.AnyUserExistsAsync();

        await Task.Delay(900); // Smooth geometric splash completion
        ProgressValue = 100;
        return !hasUsers;
    }
}

public sealed class FirstAdminSetupViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly Action<UserProfileDto> _onSetupCompleted;

    private string _username = "admin";
    private string _displayName = "أحمد نوار المامو";
    private string _password = string.Empty;
    private string _pin = string.Empty;
    private string? _errorMessage;
    private bool _isBusy;

    public FirstAdminSetupViewModel(IAuthService authService, Action<UserProfileDto> onSetupCompleted)
    {
        _authService = authService;
        _onSetupCompleted = onSetupCompleted;
        SubmitCommand = new AsyncRelayCommand(_ => SubmitAsync(), _ => !IsBusy);
    }

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public string Password { get => _password; set => SetProperty(ref _password, value); }
    public string Pin { get => _pin; set => SetProperty(ref _pin, value); }
    public string? ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }

    public AsyncRelayCommand SubmitCommand { get; }

    private async Task SubmitAsync()
    {
        ErrorMessage = null;
        IsBusy = true;
        try
        {
            var user = await _authService.CreateFirstAdminAsync(
                new SetupFirstAdminRequest(Username, DisplayName, Password, string.IsNullOrWhiteSpace(Pin) ? null : Pin));

            var modules = await _authService.GetUserModulesAsync(user.Id);
            _onSetupCompleted(new UserProfileDto(
                user.Id,
                user.Username,
                user.DisplayName,
                user.Role.ToString(),
                modules.Select(m => m.ToString()).ToList()));
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}

public sealed class LoginViewModel : ObservableObject
{
    private readonly IAuthService _authService;
    private readonly Action<UserProfileDto> _onLoginSuccess;

    private string _username = string.Empty;
    private string _secret = string.Empty;
    private bool _isPinLogin;
    private string? _errorMessage;
    private bool _isBusy;

    public LoginViewModel(IAuthService authService, Action<UserProfileDto> onLoginSuccess)
    {
        _authService = authService;
        _onLoginSuccess = onLoginSuccess;
        LoginCommand = new AsyncRelayCommand(_ => ExecuteLoginAsync(), _ => !IsBusy);
    }

    public string Username { get => _username; set => SetProperty(ref _username, value); }
    public string Secret { get => _secret; set => SetProperty(ref _secret, value); }
    public bool IsPinLogin { get => _isPinLogin; set => SetProperty(ref _isPinLogin, value); }
    public string? ErrorMessage { get => _errorMessage; set => SetProperty(ref _errorMessage, value); }
    public bool IsBusy { get => _isBusy; set => SetProperty(ref _isBusy, value); }

    public AsyncRelayCommand LoginCommand { get; }

    private async Task ExecuteLoginAsync()
    {
        ErrorMessage = null;
        if (string.IsNullOrWhiteSpace(Username) || string.IsNullOrWhiteSpace(Secret))
        {
            ErrorMessage = "يُرجى إدخال اسم المستخدم وكلمة المرور أو رمز PIN.";
            return;
        }

        IsBusy = true;
        try
        {
            var user = await _authService.ValidateCredentialsAsync(
                new LoginRequest(Username, Secret, IsPinLogin, DeviceName: Environment.MachineName));

            if (user is null)
            {
                ErrorMessage = "بيانات الدخول غير صحيحة أو الحساب معطل.";
                return;
            }

            var modules = await _authService.GetUserModulesAsync(user.Id);
            _onLoginSuccess(new UserProfileDto(
                user.Id,
                user.Username,
                user.DisplayName,
                user.Role.ToString(),
                modules.Select(m => m.ToString()).ToList()));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"حدث خطأ أثناء تسجيل الدخول: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
