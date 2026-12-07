using MAMO.Contracts.Auth;
using MAMO.Contracts.Devices;
using MAMO.Core.Entities;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace MAMO.Tests;

public sealed class DatabaseAndSecurityTests : IDisposable
{
    private readonly string _tempRoot;
    private readonly ServiceProvider _provider;

    public DatabaseAndSecurityTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "MAMO_ERP_TESTS", Guid.NewGuid().ToString("N"));
        var services = new ServiceCollection();
        services.AddMamoInfrastructure(_tempRoot);
        _provider = services.BuildServiceProvider();
    }

    [Fact]
    public async Task InitializeAsync_SeedsBuildingMaterialsCatalogAndWalMode()
    {
        var initializer = _provider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync();

        var factory = _provider.GetRequiredService<IDbContextFactory<MamoDbContext>>();
        await using var db = await factory.CreateDbContextAsync();

        var categories = await db.Categories.ToListAsync();
        var units = await db.UnitsOfMeasure.ToListAsync();

        Assert.Contains(categories, c => c.Name.Contains("حديد"));
        Assert.Contains(categories, c => c.Name.Contains("سباكة"));
        Assert.Contains(units, u => u.Name == "متر");
        Assert.Contains(units, u => u.Name == "طن");
        Assert.Contains(units, u => u.Name == "كيس 50 كغ");
    }

    [Fact]
    public async Task AuthService_CreatesFirstAdminOnceAndValidatesPasswordAndPin()
    {
        var initializer = _provider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync();

        var auth = _provider.GetRequiredService<IAuthService>();
        Assert.False(await auth.AnyUserExistsAsync());

        var admin = await auth.CreateFirstAdminAsync(
            new SetupFirstAdminRequest("admin", "أحمد نوار المامو", "StrongPass!23", "1945"));

        Assert.Equal(UserRole.MainAdmin, admin.Role);
        Assert.True(await auth.AnyUserExistsAsync());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            auth.CreateFirstAdminAsync(new SetupFirstAdminRequest("other", "Other", "Pass1234", null)));

        var okPass = await auth.ValidateCredentialsAsync(new LoginRequest("admin", "StrongPass!23"));
        var okPin = await auth.ValidateCredentialsAsync(new LoginRequest("admin", "1945", IsPinLogin: true));
        var badPass = await auth.ValidateCredentialsAsync(new LoginRequest("admin", "WrongPassword"));

        Assert.NotNull(okPass);
        Assert.NotNull(okPin);
        Assert.Null(badPass);
    }

    [Fact]
    public async Task IdempotencyService_PreventsDuplicateExecutionOnSyncRetry()
    {
        var initializer = _provider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync();

        var idempotency = _provider.GetRequiredService<IIdempotencyService>();
        var executionCounter = 0;
        const string opId = "op-android-sync-001";

        var first = await idempotency.ExecuteOnceAsync(
            opId,
            "CREATE_INVOICE",
            "android-dev-1",
            _ =>
            {
                executionCounter++;
                return Task.FromResult("{\"invoiceNo\":\"INV-1001\"}");
            });

        var duplicateRetry = await idempotency.ExecuteOnceAsync(
            opId,
            "CREATE_INVOICE",
            "android-dev-1",
            _ =>
            {
                executionCounter++;
                return Task.FromResult("{\"invoiceNo\":\"INV-1002\"}");
            });

        Assert.False(first.WasDuplicate);
        Assert.True(duplicateRetry.WasDuplicate);
        Assert.Equal(1, executionCounter);
        Assert.Equal(first.ResultJson, duplicateRetry.ResultJson);
    }

    [Fact]
    public async Task DevicePairingAndDashboardQuery_ReflectRealDatabaseState()
    {
        var initializer = _provider.GetRequiredService<DatabaseInitializer>();
        await initializer.InitializeAsync();

        var auth = _provider.GetRequiredService<IAuthService>();
        var admin = await auth.CreateFirstAdminAsync(
            new SetupFirstAdminRequest("admin", "أحمد نوار المامو", "Secret123", null));

        var pairing = _provider.GetRequiredService<IDevicePairingService>();
        var tokenResp = await pairing.GeneratePairingTokenAsync(
            admin.Id,
            "http://192.168.137.1:5050",
            ["http://192.168.137.1:5050"]);

        var pairResp = await pairing.PairDeviceAsync(
            new PairDeviceRequest(tokenResp.TokenCode, "android-phone-01", "Samsung A55"));

        Assert.True(pairResp.Success);
        Assert.NotNull(pairResp.DeviceSecret);
        Assert.True(await pairing.ValidateDeviceSecretAsync("android-phone-01", pairResp.DeviceSecret!));

        // Reuse of same temporary token must fail
        var secondAttempt = await pairing.PairDeviceAsync(
            new PairDeviceRequest(tokenResp.TokenCode, "android-phone-02", "Other Phone"));
        Assert.False(secondAttempt.Success);

        // Seed one real sale & expense to verify DashboardQueryService calculates real profit
        var factory = _provider.GetRequiredService<IDbContextFactory<MamoDbContext>>();
        await using (var db = await factory.CreateDbContextAsync())
        {
            db.SalesInvoices.Add(new SalesInvoice
            {
                InvoiceNumber = "INV-001",
                CreatedByUserId = admin.Id,
                PaymentMethod = PaymentMethod.Cash,
                Status = InvoiceStatus.Posted,
                SubTotal = 500m,
                NetTotal = 500m,
                TotalCogs = 320m,
                PaidAmount = 500m,
                IssuedAtUtc = DateTime.UtcNow
            });
            db.Expenses.Add(new Expense
            {
                Category = "كهرباء",
                Amount = 30m,
                CreatedByUserId = admin.Id,
                ExpenseDateUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var dashboard = _provider.GetRequiredService<IDashboardQueryService>();
        var summary = await dashboard.GetSummaryAsync(LocalServerState.Running, "http://192.168.137.1:5050");

        Assert.Equal(500m, summary.TodaySalesTotal);
        Assert.Equal(180m, summary.GrossProfit);
        Assert.Equal(150m, summary.NetProfit);
        Assert.Equal(1, summary.ConnectedDevicesCount);

        // Revoking device immediately invalidates its secret
        await pairing.RevokeDeviceAsync(pairResp.DeviceId!.Value, admin.Id);
        Assert.False(await pairing.ValidateDeviceSecretAsync("android-phone-01", pairResp.DeviceSecret!));
    }

    public void Dispose()
    {
        _provider.Dispose();
        try
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, recursive: true);
            }
        }
        catch
        {
            // Ignore temp cleanup lock
        }
    }
}
