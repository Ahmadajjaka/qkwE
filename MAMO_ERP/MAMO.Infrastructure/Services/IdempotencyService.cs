using MAMO.Contracts.Sync;
using MAMO.Core.Entities;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Services;

public sealed class IdempotencyService : IIdempotencyService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;
    private readonly SqliteWriteCoordinator _writeCoordinator;

    public IdempotencyService(
        IDbContextFactory<MamoDbContext> contextFactory,
        SqliteWriteCoordinator writeCoordinator)
    {
        _contextFactory = contextFactory;
        _writeCoordinator = writeCoordinator;
    }

    public async Task<OperationReceiptDto> ExecuteOnceAsync(
        string operationId,
        string operationType,
        string? deviceIdentifier,
        Func<CancellationToken, Task<string>> action,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationType);

        await _writeCoordinator.WriteLock.WaitAsync(ct);
        try
        {
            await using var db = await _contextFactory.CreateDbContextAsync(ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);

            var existing = await db.ProcessedOperations
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.OperationId == operationId, ct);

            if (existing is not null)
            {
                return new OperationReceiptDto(
                    OperationId: existing.OperationId,
                    WasDuplicate: true,
                    Success: true,
                    Message: "تم تنفيذ هذه العملية مسبقاً؛ تم تجاهل التكرار بأمان.",
                    ResultJson: existing.ResultJson,
                    ProcessedAtUtc: existing.ProcessedAtUtc);
            }

            var resultJson = await action(ct);
            var now = DateTime.UtcNow;

            db.ProcessedOperations.Add(new ProcessedOperation
            {
                OperationId = operationId,
                OperationType = operationType,
                DeviceIdentifier = deviceIdentifier,
                ResultJson = resultJson,
                ProcessedAtUtc = now
            });

            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            return new OperationReceiptDto(
                OperationId: operationId,
                WasDuplicate: false,
                Success: true,
                Message: "تم تنفيذ العملية وحفظها في قاعدة البيانات المركزية.",
                ResultJson: resultJson,
                ProcessedAtUtc: now);
        }
        finally
        {
            _writeCoordinator.WriteLock.Release();
        }
    }
}
