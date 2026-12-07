using System.Text.Json;
using MAMO.Contracts.Auth;
using MAMO.Contracts.Devices;
using MAMO.Contracts.Sync;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using MAMO.Infrastructure.Security;
using MAMO.Server.Hubs;
using MAMO.Server.Security;
using MAMO.Server.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace MAMO.Server;

public sealed class LocalServerHostController : ILocalServerController, IAsyncDisposable
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly AppDataPaths _paths;
    private readonly SqliteWriteCoordinator _writeCoordinator;
    private readonly LocalSecretStore _secretStore;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IAuthService _authService;
    private readonly IDashboardQueryService _dashboardService;
    private readonly IDevicePairingService _deviceService;
    private readonly IIdempotencyService _idempotencyService;
    private readonly IAuditService _auditService;
    private readonly INetworkInfoService _networkInfoService;

    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private WebApplication? _app;
    private LocalServerState _state = LocalServerState.Stopped;

    public LocalServerHostController(
        IDbContextFactory<MamoDbContext> contextFactory,
        AppDataPaths paths,
        SqliteWriteCoordinator writeCoordinator,
        LocalSecretStore secretStore,
        IPasswordHasher passwordHasher,
        IAuthService authService,
        IDashboardQueryService dashboardService,
        IDevicePairingService deviceService,
        IIdempotencyService idempotencyService,
        IAuditService auditService,
        INetworkInfoService networkInfoService)
    {
        _contextFactory = contextFactory;
        _paths = paths;
        _writeCoordinator = writeCoordinator;
        _secretStore = secretStore;
        _passwordHasher = passwordHasher;
        _authService = authService;
        _dashboardService = dashboardService;
        _deviceService = deviceService;
        _idempotencyService = idempotencyService;
        _auditService = auditService;
        _networkInfoService = networkInfoService;
    }

    public LocalServerState State
    {
        get => _state;
        private set
        {
            if (_state != value)
            {
                _state = value;
                StateChanged?.Invoke(this, value);
            }
        }
    }

    public int Port { get; private set; } = 5050;
    public string ServerId { get; private set; } = "MAMO-CENTRAL";

    public event EventHandler<LocalServerState>? StateChanged;

    public IHubContext<ErpHub>? TryGetHubContext()
        => _app?.Services.GetService<IHubContext<ErpHub>>();

    public async Task StartAsync(CancellationToken ct = default)
    {
        await _lifecycleLock.WaitAsync(ct);
        try
        {
            if (_app is not null && State == LocalServerState.Running)
            {
                return;
            }

            State = LocalServerState.Starting;

            await using (var db = await _contextFactory.CreateDbContextAsync(ct))
            {
                var portSetting = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "ServerPort", ct);
                if (portSetting is not null && int.TryParse(portSetting.Value, out var parsedPort) && parsedPort is > 1024 and < 65535)
                {
                    Port = parsedPort;
                }

                var serverIdSetting = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == "ServerId", ct);
                if (serverIdSetting is not null && !string.IsNullOrWhiteSpace(serverIdSetting.Value))
                {
                    ServerId = serverIdSetting.Value;
                }
            }

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseKestrel(options =>
            {
                options.ListenAnyIP(Port);
            });

            builder.Logging.ClearProviders();
            builder.Logging.AddDebug();

            // Share central host singletons with the embedded Kestrel container
            builder.Services.AddSingleton(_contextFactory);
            builder.Services.AddSingleton(_paths);
            builder.Services.AddSingleton(_writeCoordinator);
            builder.Services.AddSingleton(_secretStore);
            builder.Services.AddSingleton(_passwordHasher);
            builder.Services.AddSingleton(_authService);
            builder.Services.AddSingleton(_dashboardService);
            builder.Services.AddSingleton(_deviceService);
            builder.Services.AddSingleton(_idempotencyService);
            builder.Services.AddSingleton(_auditService);
            builder.Services.AddSingleton(_networkInfoService);
            builder.Services.AddSingleton<ILocalServerController>(this);
            builder.Services.AddSingleton<JwtTokenService>();
            builder.Services.AddSingleton<IRealtimeBroadcaster>(_ => new SignalRRealtimeBroadcaster(TryGetHubContext));

            var signingKey = new SymmetricSecurityKey(_secretStore.GetOrCreateJwtSigningKey());

            builder.Services
                .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer(options =>
                {
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = "MAMO.ERP.Local",
                        ValidateAudience = true,
                        ValidAudience = "MAMO.ERP.Clients",
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = signingKey,
                        ValidateLifetime = true,
                        ClockSkew = TimeSpan.FromMinutes(2)
                    };

                    options.Events = new JwtBearerEvents
                    {
                        OnMessageReceived = context =>
                        {
                            var accessToken = context.Request.Query["access_token"];
                            var path = context.HttpContext.Request.Path;
                            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs/erp"))
                            {
                                context.Token = accessToken;
                            }
                            return Task.CompletedTask;
                        }
                    };
                });

            builder.Services.AddAuthorization();
            builder.Services.AddSignalR();
            builder.Services.AddHostedService<UdpDiscoveryBroadcaster>();
            builder.Services.AddHostedService<DeviceWatchdogService>();

            var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();

            MapEndpoints(app);
            app.MapHub<ErpHub>("/hubs/erp");

            await app.StartAsync(ct);
            _app = app;
            State = LocalServerState.Running;

            await _auditService.RecordAsync(
                null,
                "النظام",
                "SERVER_STARTED",
                "LocalServer",
                ServerId,
                $"تم تشغيل خادم MAMO ERP المحلي على المنفذ {Port}.");
        }
        catch
        {
            State = LocalServerState.Faulted;
            throw;
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    public async Task StopAsync(CancellationToken ct = default)
    {
        await _lifecycleLock.WaitAsync(ct);
        try
        {
            if (_app is null)
            {
                State = LocalServerState.Stopped;
                return;
            }

            await _app.StopAsync(ct);
            await _app.DisposeAsync();
            _app = null;
            State = LocalServerState.Stopped;

            await _auditService.RecordAsync(
                null,
                "النظام",
                "SERVER_STOPPED",
                "LocalServer",
                ServerId,
                "تم إيقاف خادم MAMO ERP المحلي.");
        }
        finally
        {
            _lifecycleLock.Release();
        }
    }

    private void MapEndpoints(WebApplication app)
    {
        app.MapGet("/api/health", (INetworkInfoService net) =>
        {
            var overview = net.GetNetworkOverview(Port, State);
            var urls = net.GetCandidateServerUrls(Port);
            return Results.Ok(new
            {
                service = "MAMO_ERP",
                storeName = "إدارة أحمد نوار المامو",
                serverId = ServerId,
                state = overview.ServerState,
                port = Port,
                hotspotActive = overview.HotspotIpAddress is not null,
                hotspotIp = overview.HotspotIpAddress,
                candidateUrls = urls,
                timestampUtc = DateTime.UtcNow
            });
        });

        app.MapGet("/api/system/bootstrap", async (IAuthService auth, CancellationToken ct) =>
        {
            var anyUser = await auth.AnyUserExistsAsync(ct);
            return Results.Ok(new SystemBootstrapStatusDto(
                RequiresFirstAdminSetup: !anyUser,
                StoreTitle: "إدارة أحمد نوار المامو",
                DatabasePath: _paths.DatabaseFilePath,
                ServerPort: Port));
        });

        app.MapPost("/api/devices/pair", async (
            PairDeviceRequest request,
            HttpContext httpContext,
            IDevicePairingService pairingService,
            IRealtimeBroadcaster broadcaster,
            CancellationToken ct) =>
        {
            var result = await pairingService.PairDeviceAsync(request, ct);
            if (!result.Success)
            {
                return Results.BadRequest(result);
            }

            var remoteIp = httpContext.Connection.RemoteIpAddress?.ToString();
            await pairingService.MarkConnectedAsync(request.DeviceIdentifier, remoteIp, null, ct);
            await broadcaster.BroadcastDevicesUpdatedAsync(ct);

            var host = httpContext.Request.Host.HasValue
                ? $"http://{httpContext.Request.Host.Value}"
                : _networkInfoService.GetCandidateServerUrls(Port).First();

            return Results.Ok(result with { ServerUrl = host });
        });

        app.MapPost("/api/auth/login", async (
            LoginRequest request,
            HttpContext httpContext,
            IAuthService auth,
            IDevicePairingService pairingService,
            JwtTokenService jwtService,
            IRealtimeBroadcaster broadcaster,
            CancellationToken ct) =>
        {
            if (!string.IsNullOrWhiteSpace(request.DeviceIdentifier))
            {
                var deviceSecret = httpContext.Request.Headers["X-Device-Secret"].FirstOrDefault();
                if (string.IsNullOrWhiteSpace(deviceSecret) ||
                    !await pairingService.ValidateDeviceSecretAsync(request.DeviceIdentifier, deviceSecret, ct))
                {
                    return Results.Json(
                        new LoginResponse(false, "هذا الجهاز غير مصرّح له أو تم إلغاء ربطه من الإدارة.", null, null),
                        statusCode: StatusCodes.Status401Unauthorized);
                }
            }

            var user = await auth.ValidateCredentialsAsync(request, ct);
            if (user is null)
            {
                return Results.Json(
                    new LoginResponse(false, "اسم المستخدم أو كلمة المرور غير صحيحة.", null, null),
                    statusCode: StatusCodes.Status401Unauthorized);
            }

            var modules = await auth.GetUserModulesAsync(user.Id, ct);
            var token = jwtService.CreateToken(user, modules, request.DeviceIdentifier);

            if (!string.IsNullOrWhiteSpace(request.DeviceIdentifier))
            {
                var ip = httpContext.Connection.RemoteIpAddress?.ToString();
                await pairingService.MarkConnectedAsync(request.DeviceIdentifier, ip, null, ct);
                await broadcaster.BroadcastDevicesUpdatedAsync(ct);
            }

            return Results.Ok(new LoginResponse(
                true,
                null,
                token,
                new UserProfileDto(
                    user.Id,
                    user.Username,
                    user.DisplayName,
                    user.Role.ToString(),
                    modules.Select(m => m.ToString()).ToList())));
        });

        app.MapGet("/api/dashboard/summary", async (
            IDashboardQueryService dashboard,
            INetworkInfoService net,
            CancellationToken ct) =>
        {
            var urls = net.GetCandidateServerUrls(Port);
            var summary = await dashboard.GetSummaryAsync(State, urls.First(), ct);
            return Results.Ok(summary);
        }).RequireAuthorization();

        app.MapGet("/api/devices", async (IDevicePairingService pairing, CancellationToken ct) =>
        {
            var devices = await pairing.GetDevicesAsync(ct);
            return Results.Ok(devices);
        }).RequireAuthorization();

        app.MapPost("/api/devices/heartbeat", async (
            HeartbeatRequest request,
            HttpContext httpContext,
            IDevicePairingService pairing,
            IRealtimeBroadcaster broadcaster,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.DeviceIdentifier))
            {
                return Results.BadRequest();
            }

            var ip = request.IpAddress ?? httpContext.Connection.RemoteIpAddress?.ToString();
            await pairing.MarkConnectedAsync(request.DeviceIdentifier, ip, request.SignalRConnectionId, ct);
            await broadcaster.BroadcastDevicesUpdatedAsync(ct);
            return Results.Ok(new { status = "متصل", serverTimeUtc = DateTime.UtcNow });
        }).RequireAuthorization();

        app.MapPost("/api/sync/operation", async (
            IdempotentOperationRequest<JsonElement> request,
            IIdempotencyService idempotency,
            IAuditService audit,
            IRealtimeBroadcaster broadcaster,
            HttpContext httpContext,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.OperationId))
            {
                return Results.BadRequest(new { error = "OperationId مطلوب لمنع تكرار العمليات." });
            }

            var actorName = httpContext.User.FindFirst("display_name")?.Value ?? "جهاز متصل";

            var receipt = await idempotency.ExecuteOnceAsync(
                request.OperationId,
                request.OperationType,
                request.DeviceIdentifier,
                async token =>
                {
                    await audit.RecordAsync(
                        null,
                        actorName,
                        request.OperationType,
                        "SyncOperation",
                        request.OperationId,
                        $"مزامنة عملية من الجهاز {request.DeviceIdentifier}: {request.OperationType}",
                        request.DeviceIdentifier,
                        token);

                    return JsonSerializer.Serialize(new
                    {
                        acknowledged = true,
                        operationId = request.OperationId,
                        syncedAtUtc = DateTime.UtcNow
                    });
                },
                ct);

            if (!receipt.WasDuplicate)
            {
                await broadcaster.BroadcastDashboardRefreshAsync(request.OperationType, ct);
            }

            return Results.Ok(receipt);
        }).RequireAuthorization();
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        _lifecycleLock.Dispose();
    }
}
