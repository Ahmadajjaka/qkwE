using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using MAMO.Infrastructure.Security;
using MAMO.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace MAMO.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddMamoInfrastructure(
        this IServiceCollection services,
        string? customDataRoot = null)
    {
        var paths = new AppDataPaths(customDataRoot);
        paths.EnsureDirectoriesCreated();

        services.AddSingleton(paths);
        services.AddSingleton<SqliteWriteCoordinator>();
        services.AddSingleton<LocalSecretStore>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<INetworkInfoService, NetworkInfoService>();

        services.AddDbContextFactory<MamoDbContext>(options =>
        {
            options.UseSqlite($"Data Source={paths.DatabaseFilePath};Pooling=True;");
        });

        services.AddSingleton<DatabaseInitializer>();
        services.AddSingleton<IAuditService, AuditService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IDashboardQueryService, DashboardQueryService>();
        services.AddSingleton<IDevicePairingService, DevicePairingService>();
        services.AddSingleton<IIdempotencyService, IdempotencyService>();

        return services;
    }
}
