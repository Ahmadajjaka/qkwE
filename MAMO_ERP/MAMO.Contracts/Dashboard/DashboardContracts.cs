namespace MAMO.Contracts.Dashboard;

public sealed record DashboardSummaryDto(
    decimal TodaySalesTotal,
    decimal TodayPurchasesTotal,
    decimal GrossProfit,
    decimal NetProfit,
    decimal TodayExpensesTotal,
    decimal CashboxBalance,
    decimal CustomerDebtsTotal,
    decimal SupplierDebtsTotal,
    decimal InventoryTotalValue,
    int LowStockProductsCount,
    int ConnectedDevicesCount,
    int ReconnectingDevicesCount,
    string ServerState,
    string ActiveServerUrl,
    DateTime GeneratedAtUtc,
    IReadOnlyList<LowStockProductDto> LowStockProducts,
    IReadOnlyList<RecentOperationDto> RecentOperations);

public sealed record LowStockProductDto(
    Guid ProductId,
    string InternalCode,
    string Name,
    string UnitName,
    decimal StockQuantity,
    decimal ReorderThreshold);

public sealed record RecentOperationDto(
    Guid Id,
    string OperationType,
    string Description,
    string ActorName,
    decimal? Amount,
    DateTime OccurredAtUtc);
