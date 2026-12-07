using System.Windows;
using MAMO.Core.Interfaces;
using MAMO.Desktop.Services;
using MAMO.Desktop.ViewModels;
using MAMO.Infrastructure;
using MAMO.Server;
using MAMO.Server.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MAMO.Desktop;

public partial class App : Application
{
    private ServiceProvider? _serviceProvider;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var services = new ServiceCollection();
        services.AddMamoInfrastructure();
        services.AddSingleton<LocalServerHostController>();
        services.AddSingleton<ILocalServerController>(sp => sp.GetRequiredService<LocalServerHostController>());
        services.AddSingleton<IRealtimeBroadcaster>(sp =>
        {
            var host = sp.GetRequiredService<LocalServerHostController>();
            return new SignalRRealtimeBroadcaster(host.TryGetHubContext);
        });
        services.AddSingleton<IMobileHotspotService, WindowsMobileHotspotService>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();

        _serviceProvider = services.BuildServiceProvider();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        var mainVm = _serviceProvider.GetRequiredService<MainWindowViewModel>();
        mainWindow.DataContext = mainVm;
        mainWindow.Show();

        await mainVm.BootAsync();
    }

    protected override async void OnExit(ExitEventArgs e)
    {
        if (_serviceProvider is not null)
        {
            var server = _serviceProvider.GetService<LocalServerHostController>();
            if (server is not null)
            {
                await server.DisposeAsync();
            }
            await _serviceProvider.DisposeAsync();
        }

        base.OnExit(e);
    }
}
