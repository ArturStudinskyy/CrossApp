using Core.Domain;
using Core.Reports;

namespace Core.Tests;

public sealed class ReportServiceTests
{
    [Theory]
    [InlineData(10, 2)]
    [InlineData(1, 0)]
    public void LowStock_CountsOnlyBelowThreshold(int threshold, int expected) =>
        Assert.Equal(expected, ReportService.LowStock(Items(), threshold).Count);

    [Fact]
    public void TopByQuantity_IsDeterministic()
    {
        var top = ReportService.TopByQuantity(Items(), 2);

        Assert.Equal(new[] { "SKU-BIG", "SKU-MID" }, top.Select(line => line.Sku));
    }

    private static Product[] Items() =>
    [
        Product.Create("P-02", "SKU-MID", "Кабель", "м", 25),
        Product.Create("P-01", "SKU-BIG", "Дріт", "м", 25),
        Product.Create("P-03", "SKU-LOW", "Гвинт", "шт", 6),
        Product.Create("P-04", "SKU-SMALL", "Гайка", "шт", 3)
    ];
}
