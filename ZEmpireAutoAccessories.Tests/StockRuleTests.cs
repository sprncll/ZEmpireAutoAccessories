using ZEmpireAutoAccessories.Controllers;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Tests;

public class StockRuleTests
{
    [Theory]
    [InlineData(3, 5, true)]
    [InlineData(5, 5, true)]
    [InlineData(6, 5, false)]
    [InlineData(0, 5, false)]   // out of stock is its own state, not "low"
    public void Low_means_in_stock_but_at_or_under_the_level(decimal stock, decimal level, bool low) =>
        Assert.Equal(low, ReorderLevels.IsLow(stock, level));

    [Fact]
    public void Suggestion_covers_the_level_plus_a_month_of_use_in_whole_pieces()
    {
        // level 5 + 0.5 a day x 30 days = 20, minus 3 on hand = 17
        Assert.Equal(17, StockLedger.Suggest(stock: 3, level: 5, dailyUse: 0.5m, soldByLength: false));
    }

    [Fact]
    public void Film_suggestions_round_up_to_whole_metres()
    {
        // 500 cm level + 20 cm a day x 30 = 1100 cm, minus 250 = 850 -> 900 cm
        Assert.Equal(900, StockLedger.Suggest(stock: 250, level: 500, dailyUse: 20, soldByLength: true));
    }

    [Fact]
    public void Nothing_is_suggested_above_the_level() =>
        Assert.Equal(0, StockLedger.Suggest(stock: 50, level: 5, dailyUse: 1, soldByLength: false));

    [Fact]
    public void Low_stock_that_is_never_used_is_topped_up_to_twice_its_level() =>
        Assert.Equal(7, StockLedger.Suggest(stock: 3, level: 5, dailyUse: 0, soldByLength: false));

    [Fact]
    public void Days_left_is_unknown_without_use()
    {
        Assert.Null(StockLedger.DaysLeft(10, 0));
        Assert.Equal(20, StockLedger.DaysLeft(10, 0.5m));
        Assert.Equal(0, StockLedger.DaysLeft(-3, 1));
    }

    [Fact]
    public void Film_is_valued_per_metre_and_pieces_per_piece()
    {
        Assert.Equal(3000, StockLedger.ValueOf(1500, soldByLength: true, unitCost: 200));
        Assert.Equal(1250, StockLedger.ValueOf(5, soldByLength: false, unitCost: 250));
        Assert.Null(StockLedger.ValueOf(5, soldByLength: false, unitCost: null));
        Assert.Equal(0, StockLedger.ValueOf(-4, soldByLength: false, unitCost: 250));
    }

    [Theory]
    [InlineData(2, "m", 200)]
    [InlineData(10, "in", 25.4)]
    [InlineData(35, "cm", 35)]
    [InlineData(4, null, 4)]
    public void Lengths_convert_to_centimetres(decimal qty, string? unit, decimal cm) =>
        Assert.Equal(cm, UnitOfMeasure.ToBase(qty, unit));

    [Fact]
    public void Stock_reads_in_metres_once_there_is_a_metre()
    {
        Assert.Equal("12.50 m", UnitOfMeasure.Describe(1250, soldByLength: true));
        Assert.Equal("99.0 cm", UnitOfMeasure.Describe(99, soldByLength: true));
        Assert.Equal("4", UnitOfMeasure.Describe(4, soldByLength: false));
    }

    [Theory]
    [InlineData("₱1,250.50", true, 1250.50)]
    [InlineData(" 300 ", true, 300)]
    [InlineData("-5", false, 0)]
    [InlineData("abc", false, 0)]
    public void Money_typed_with_a_peso_sign_and_commas_is_read(string text, bool ok, decimal value)
    {
        Assert.Equal(ok, InventoryController.TryMoney(text, out var v));
        if (ok) Assert.Equal(value, v);
    }
}
