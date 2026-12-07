namespace MAMO.Contracts.Sync;

public sealed record IdempotentOperationRequest<TPayload>(
    string OperationId,
    string DeviceIdentifier,
    string OperationType,
    DateTime CreatedAtUtc,
    TPayload Payload);

public sealed record OperationReceiptDto(
    string OperationId,
    bool WasDuplicate,
    bool Success,
    string Message,
    string ResultJson,
    DateTime ProcessedAtUtc);
