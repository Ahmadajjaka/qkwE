namespace MAMO.Core.Accounting;

/// <summary>
/// Core financial and inventory valuation formulas for MAMO ERP.
/// Enforces Moving Weighted Average Cost and strict separation of owner withdrawals from operating expenses.
/// </summary>
public static class AccountingCalculator
{
    public static decimal CalculateMovingWeightedAverageCost(
        decimal currentStockQty,
        decimal currentAverageCost,
        decimal addedQty,
        decimal addedUnitCost)
    {
        if (addedQty <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(addedQty), "الكمية المشتراة يجب أن تكون أكبر من صفر.");
        }

        if (addedUnitCost < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(addedUnitCost), "تكلفة الوحدة لا يمكن أن تكون سالبة.");
        }

        if (currentStockQty <= 0)
        {
            return decimal.Round(addedUnitCost, 4, MidpointRounding.AwayFromZero);
        }

        var existingInventoryValue = currentStockQty * currentAverageCost;
        var addedInventoryValue = addedQty * addedUnitCost;
        var totalQty = currentStockQty + addedQty;

        return decimal.Round((existingInventoryValue + addedInventoryValue) / totalQty, 4, MidpointRounding.AwayFromZero);
    }

    public static decimal CalculateGrossProfit(decimal netSales, decimal costOfGoodsSold)
        => decimal.Round(netSales - costOfGoodsSold, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateNetProfit(decimal grossProfit, decimal operatingExpenses)
        => decimal.Round(grossProfit - operatingExpenses, 2, MidpointRounding.AwayFromZero);

    public static decimal CalculateCashboxBalance(decimal openingBalance, decimal totalReceipts, decimal totalPayments)
        => decimal.Round(openingBalance + totalReceipts - totalPayments, 2, MidpointRounding.AwayFromZero);
}
