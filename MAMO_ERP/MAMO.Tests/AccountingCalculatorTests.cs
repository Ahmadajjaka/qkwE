using MAMO.Core.Accounting;
using Xunit;

namespace MAMO.Tests;

public sealed class AccountingCalculatorTests
{
    [Fact]
    public void MovingWeightedAverageCost_UpdatesAccuratelyAcrossPurchases()
    {
        // Initial stock: 100 bags @ 5.00
        // Purchase: 100 bags @ 7.00 -> Expected Avg = 6.00
        var avg = AccountingCalculator.CalculateMovingWeightedAverageCost(100m, 5.00m, 100m, 7.00m);
        Assert.Equal(6.0000m, avg);

        // Next purchase: 50 bags @ 9.00 -> (200*6 + 50*9) / 250 = 1650 / 250 = 6.60
        var avg2 = AccountingCalculator.CalculateMovingWeightedAverageCost(200m, avg, 50m, 9.00m);
        Assert.Equal(6.6000m, avg2);
    }

    [Fact]
    public void MovingWeightedAverageCost_WhenStockIsZero_UsesNewCost()
    {
        var avg = AccountingCalculator.CalculateMovingWeightedAverageCost(0m, 4.50m, 25m, 8.25m);
        Assert.Equal(8.2500m, avg);
    }

    [Fact]
    public void ProfitAndCashboxFormulas_ExcludeOwnerWithdrawalsFromOperatingExpenses()
    {
        const decimal netSales = 1500m;
        const decimal cogs = 950m;
        const decimal operatingExpenses = 120m;

        var gross = AccountingCalculator.CalculateGrossProfit(netSales, cogs);
        var net = AccountingCalculator.CalculateNetProfit(gross, operatingExpenses);
        var cashbox = AccountingCalculator.CalculateCashboxBalance(500m, 1500m, 400m);

        Assert.Equal(550m, gross);
        Assert.Equal(430m, net);
        Assert.Equal(1600m, cashbox);
    }
}
