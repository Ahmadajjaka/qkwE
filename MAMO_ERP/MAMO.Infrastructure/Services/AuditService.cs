using MAMO.Core.Entities;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Services;

public sealed class AuditService : IAuditService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly SqliteWriteCoordinator _writeCoordinator;

    public AuditService(IDbContextFactory<MamoDbContext> contextFactory, SqliteWriteCoordinator writeCoordinator)
    {
        _contextFactory = contextFactory;
        _writeCoordinator = writeCoordinator;
    }

    public async Task RecordAsync(
        Guid? userId,
        string actorName,
        string action,
        string entityName,
        string? entityId,
        string details,
        string? sourceDevice = "WindowsDesktop",
        CancellationToken ct = default)
    {
        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = userId,
                ActorName = actorName,
                Action = action,
                EntityName = entityName,
                EntityId = entityId,
                Details = details,
                SourceDevice = sourceDevice,
                OccurredAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync(ct);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }
}
