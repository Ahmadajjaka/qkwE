using MAMO.Contracts.Dashboard;
using MAMO.Core.Accounting;
using MAMO.Core.Enums;
using MAMO.Core.Interfaces;
using MAMO.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Services;

public sealed class DashboardQueryService : IDashboardQueryService
{
    private readonly IDbContextFactory<MamoDbContext> _contextFactory;

    public DashboardQueryService(IDbContextFactory<MamoDbContext> contextFactory)
    {
        _contextFactory = contextFactory;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(
        LocalServerState serverState,
        string activeServerUrl,
        CancellationToken ct = default)
    {
        await using var db = await _contextFactory.CreateDbContextAsync(ct);

        var todayStartUtc = DateTime.UtcNow.Date;
        var tomorrowStartUtc = todayStartUtc.AddDays(1);

        var todaySales = await db.SalesInvoices
            .AsNoTracking()
            .Where(s => s.Status == InvoiceStatus.Posted && s.IssuedAtUtc >= todayStartUtc && s.IssuedAtUtc < tomorrowStartUtc)
            .Select(s => new { s.NetTotal, s.TotalCogs })
            .ToListAsync(ct);

        var todaySalesTotal = todaySales.Sum(s => s.NetTotal);
        var todayCogsTotal = todaySales.Sum(s => s.TotalCogs);

        var todayPurchasesList = await db.PurchaseInvoices
            .AsNoTracking()
            .Where(p => p.Status == InvoiceStatus.Posted && p.IssuedAtUtc >= todayStartUtc && p.IssuedAtUtc < tomorrowStartUtc)
            .Select(p => p.NetTotal)
            .ToListAsync(ct);
        var todayPurchasesTotal = todayPurchasesList.Sum();

        var todayExpensesList = await db.Expenses
            .AsNoTracking()
            .Where(e => e.ExpenseDateUtc >= todayStartUtc && e.ExpenseDateUtc < tomorrowStartUtc)
            .Select(e => e.Amount)
            .ToListAsync(ct);
        var todayExpensesTotal = todayExpensesList.Sum();

        var grossProfit = AccountingCalculator.CalculateGrossProfit(todaySalesTotal, todayCogsTotal);
        var netProfit = AccountingCalculator.CalculateNetProfit(grossProfit, todayExpensesTotal);

        // Cashbox balance: current open shift or latest shift
        var activeShift = await db.CashboxShifts
            .AsNoTracking()
            .OrderByDescending(s => s.OpenedAtUtc)
            .FirstOrDefaultAsync(ct);

        decimal cashboxBalance = 0m;
        if (activeShift is not null)
        {
            var txList = await db.CashboxTransactions
                .AsNoTracking()
                .Where(t => t.ShiftId == activeShift.Id)
                .Select(t => new { t.TransactionType, t.Amount })
                .ToListAsync(ct);

            var receipts = txList
                .Where(t => t.TransactionType is CashboxTransactionType.Receipt or CashboxTransactionType.TransferIn)
                .Sum(t => t.Amount);
            var payments = txList
                .Where(t => t.TransactionType is CashboxTransactionType.Payment or CashboxTransactionType.TransferOut)
                .Sum(t => t.Amount);

            cashboxBalance = AccountingCalculator.CalculateCashboxBalance(activeShift.OpeningBalance, receipts, payments);
        }

        var customerDebtsList = await db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive && c.CurrentDebtBalance > 0)
            .Select(c => c.CurrentDebtBalance)
            .ToListAsync(ct);
        var customerDebtsTotal = customerDebtsList.Sum();

        var supplierDebtsList = await db.Suppliers
            .AsNoTracking()
            .Where(s => s.IsActive && s.CurrentDebtBalance > 0)
            .Select(s => s.CurrentDebtBalance)
            .ToListAsync(ct);
        var supplierDebtsTotal = supplierDebtsList.Sum();

        var productsSnapshot = await db.Products
            .AsNoTracking()
            .Where(p => p.IsActive)
            .Include(p => p.BaseUnit)
            .Select(p => new
            {
                p.Id,
                p.InternalCode,
                p.Name,
                UnitName = p.BaseUnit.Name,
                p.StockQuantity,
                p.WeightedAverageCost,
                p.ReorderThreshold
            })
            .ToListAsync(ct);

        var inventoryTotalValue = decimal.Round(
            productsSnapshot.Sum(p => p.StockQuantity * p.WeightedAverageCost),
            2,
            MidpointRounding.AwayFromZero);

        var lowStockList = productsSnapshot
            .Where(p => p.StockQuantity <= p.ReorderThreshold)
            .OrderBy(p => p.StockQuantity)
            .Take(10)
            .Select(p => new LowStockProductDto(
                p.Id,
                p.InternalCode,
                p.Name,
                p.UnitName,
                p.StockQuantity,
                p.ReorderThreshold))
            .ToList();

        var devices = await db.ConnectedDevices
            .AsNoTracking()
            .Where(d => !d.IsRevoked && d.IsApproved)
            .Select(d => d.Status)
            .ToListAsync(ct);

        var connectedCount = devices.Count(s => s == DeviceConnectionStatus.Connected);
        var reconnectingCount = devices.Count(s => s == DeviceConnectionStatus.Reconnecting);

        var recentLogs = await db.AuditLogs
            .AsNoTracking()
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(12)
            .Select(a => new RecentOperationDto(
                a.Id,
                a.Action,
                a.Details,
                a.ActorName,
                null,
                a.OccurredAtUtc))
            .ToListAsync(ct);

        var serverStateText = serverState switch
        {
            LocalServerState.Running => "يعمل",
            LocalServerState.Starting => "جاري التشغيل",
            LocalServerState.Faulted => "خطأ في التشغيل",
            _ => "متوقف"
        };

        return new DashboardSummaryDto(
            TodaySalesTotal: todaySalesTotal,
            TodayPurchasesTotal: todayPurchasesTotal,
            GrossProfit: grossProfit,
            NetProfit: netProfit,
            TodayExpensesTotal: todayExpensesTotal,
            CashboxBalance: cashboxBalance,
            CustomerDebtsTotal: customerDebtsTotal,
            SupplierDebtsTotal: supplierDebtsTotal,
            InventoryTotalValue: inventoryTotalValue,
            LowStockProductsCount: lowStockList.Count,
            ConnectedDevicesCount: connectedCount,
            ReconnectingDevicesCount: reconnectingCount,
            ServerState: serverStateText,
            ActiveServerUrl: activeServerUrl,
            GeneratedAtUtc: DateTime.UtcNow,
            LowStockProducts: lowStockList,
            RecentOperations: recentLogs);
    }
}
