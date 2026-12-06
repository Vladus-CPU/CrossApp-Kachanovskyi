using Core.Reports;

namespace Core.Tests;

public class ReportServiceTests
{
    private static readonly string[] ExpectedOrderIds = ["ORD-A", "ORD-B"];

    [Theory]
    [InlineData(100, 2)]
    [InlineData(200, 0)]
    public void ExpensiveOrdersCountsOnlyAboveThreshold(int threshold, int expected)
    {
        var result = ReportService.ExpensiveOrders(TestData.Orders(), threshold);

        Assert.Equal(expected, result.Count);
    }

    [Fact]
    public void TopOrdersIsDeterministic()
    {
        var result = ReportService.TopOrders(TestData.Orders(), 2);

        Assert.Equal(ExpectedOrderIds, result.Select(o => o.OrderId));
    }

    [Fact]
    public void TotalsCalculatesCorrectly()
    {
        var result = ReportService.Totals(TestData.Orders());

        Assert.Equal(3, result.Count);
        Assert.Equal(450m, result.Total);
        Assert.Equal(150m, result.Average);
        Assert.Equal(200m, result.Max);
    }
}
