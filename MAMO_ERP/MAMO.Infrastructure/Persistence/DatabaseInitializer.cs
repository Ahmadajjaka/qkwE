using System.Security.Cryptography;
using MAMO.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Persistence;

public sealed class SqliteWriteCoordinator
{
    public SemaphoreSlim WriteLock { get; } = new(1, 1);
}

public sealed class DatabaseInitializer
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly AppDataPaths _paths;

    public DatabaseInitializer(IDbContextFactory<MamoDbContext> contextFactory, AppDataPaths paths)
    {
        _contextFactory = contextFactory;
        _paths = paths;
    }

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        _paths.EnsureDirectoriesCreated();

        await using var db = await _contextFactory.CreateDbContextAsync(ct);
        await db.Database.EnsureCreatedAsync(ct);

        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA busy_timeout=5000;", ct);
        await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys=ON;", ct);

        await SeedBuildingMaterialsDefaultsAsync(db, ct);
        await SeedAppSettingsAsync(db, ct);
    }

    private static async Task SeedBuildingMaterialsDefaultsAsync(MamoDbContext db, CancellationToken ct)
    {
        if (!await db.Categories.AnyAsync(ct))
        {
            var defaultCategories = new[]
            {
                new Category { Name = "حديد وإسمنت ومواد بناء", Description = "حديد التسليح، الإسمنت، الرمل، والبلوك" },
                new Category { Name = "أدوات سباكة وتمديدات", Description = "مواسير، محابس، وصلات، ومستلزمات صحية" },
                new Category { Name = "كهربائيات وإنارة", Description = "أسلاك، قواطع، مفاتيح، ولمبات" },
                new Category { Name = "دهانات ومواد عزل", Description = "أصباغ، معجون، وعوازل مائية وحرارية" },
                new Category { Name = "عدد يدوية وكهربائية", Description = "مفاتيح ربط، مطارق، مثاقب، وأقراص قص" },
                new Category { Name = "مسامير وبراغي وخردوات", Description = "مسامير، براغي، أقفال، ومفصلات" }
            };
            db.Categories.AddRange(defaultCategories);
        }

        if (!await db.UnitsOfMeasure.AnyAsync(ct))
        {
            var defaultUnits = new[]
            {
                new UnitOfMeasure { Name = "حبة", Symbol = "قطعة", SupportsFractionalQuantity = false },
                new UnitOfMeasure { Name = "كرتون", Symbol = "كرتون", SupportsFractionalQuantity = false },
                new UnitOfMeasure { Name = "متر", Symbol = "م", SupportsFractionalQuantity = true },
                new UnitOfMeasure { Name = "ربطة", Symbol = "ربطة", SupportsFractionalQuantity = false },
                new UnitOfMeasure { Name = "كيس 50 كغ", Symbol = "كيس", SupportsFractionalQuantity = false },
                new UnitOfMeasure { Name = "كيلو", Symbol = "كغ", SupportsFractionalQuantity = true },
                new UnitOfMeasure { Name = "طن", Symbol = "طن", SupportsFractionalQuantity = true },
                new UnitOfMeasure { Name = "لتر", Symbol = "لتر", SupportsFractionalQuantity = true }
            };
            db.UnitsOfMeasure.AddRange(defaultUnits);
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedAppSettingsAsync(MamoDbContext db, CancellationToken ct)
    {
        async Task EnsureSetting(string key, string value)
        {
            if (!await db.AppSettings.AnyAsync(s => s.Key == key, ct))
            {
                db.AppSettings.Add(new AppSetting { Key = key, Value = value });
            }
        }

        await EnsureSetting("StoreName", "إدارة أحمد نوار المامو");
        await EnsureSetting("SystemName", "MAMO ERP");
        await EnsureSetting("CurrencyCode", "USD");
        await EnsureSetting("ServerPort", "5050");
        await EnsureSetting("ServerId", Guid.NewGuid().ToString("N"));
        await EnsureSetting("HotspotSsid", "MAMO_ERP_BACKUP");
        await EnsureSetting("HotspotPassphrase", GenerateStrongHotspotPassphrase());

        await db.SaveChangesAsync(ct);
    }

    private static string GenerateStrongHotspotPassphrase()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        Span<byte> bytes = stackalloc byte[12];
        RandomNumberGenerator.Fill(bytes);
        var result = new char[12];
        for (var i = 0; i < result.Length; i++)
        {
            result[i] = chars[bytes[i] % chars.Length];
        }
        return new string(result);
    }
}
