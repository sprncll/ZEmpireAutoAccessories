using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Tests;

public class InventoryServiceTests
{
    [Fact]
    public async Task Stock_in_then_out_leaves_the_difference()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await inv.StockIn(TestDb.Mats, 10, TestDb.User);
        await inv.StockOut(TestDb.Mats, 3, TestDb.User);

        Assert.Equal(7, await inv.GetStockOnHand(TestDb.Mats));
    }

    [Fact]
    public async Task A_product_with_no_movements_has_nothing_on_hand()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        Assert.Equal(0, await inv.GetStockOnHand(TestDb.Visor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Zero_or_negative_quantities_are_refused(decimal qty)
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await Assert.ThrowsAsync<ArgumentException>(() => inv.StockIn(TestDb.Mats, qty, TestDb.User));
        await Assert.ThrowsAsync<ArgumentException>(() => inv.StockOut(TestDb.Mats, qty, TestDb.User));
    }

    [Fact]
    public async Task Taking_out_more_than_is_on_hand_is_refused_and_changes_nothing()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);
        await inv.StockIn(TestDb.Mats, 2, TestDb.User);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => inv.StockOut(TestDb.Mats, 5, TestDb.User));

        Assert.Contains("Not enough stock", ex.Message);
        Assert.Equal(2, await inv.GetStockOnHand(TestDb.Mats));
    }

    [Fact]
    public async Task An_unknown_product_is_refused()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => inv.StockIn(999, 1, TestDb.User));
    }

    [Fact]
    public async Task Roll_goods_typed_in_metres_are_stored_in_centimetres()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await inv.StockIn(TestDb.Tint, 30, TestDb.User, UnitOfMeasure.Meter);
        await inv.StockOut(TestDb.Tint, 150, TestDb.User, UnitOfMeasure.Centimeter);

        Assert.Equal(2850, await inv.GetStockOnHand(TestDb.Tint));
    }

    [Fact]
    public async Task A_unit_on_a_piece_product_is_ignored()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await inv.StockIn(TestDb.Mats, 4, TestDb.User, UnitOfMeasure.Meter);

        Assert.Equal(4, await inv.GetStockOnHand(TestDb.Mats));
    }

    [Fact]
    public async Task Every_movement_is_tagged_with_its_reason_and_reference()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);

        await inv.StockIn(TestDb.Mats, 5, TestDb.User,
            tag: new StockTag(StockReasons.Delivery, Reference: "DR-1001", UnitCost: 250m));
        await inv.StockOut(TestDb.Mats, 1, TestDb.User);

        var infos = await db.TransactionInfos.Include(i => i.Transaction).ToListAsync();
        Assert.Equal(2, infos.Count);

        var delivery = infos.Single(i => i.Transaction.TransactionType == "IN");
        Assert.Equal(StockReasons.Delivery, delivery.Reason);
        Assert.Equal("DR-1001", delivery.Reference);
        Assert.Equal(250m, delivery.UnitCost);

        // No reason given is recorded as Other, never left blank.
        Assert.Equal(StockReasons.Other, infos.Single(i => i.Transaction.TransactionType == "OUT").Reason);
    }

    [Fact]
    public async Task A_document_short_on_one_line_posts_nothing()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);
        await inv.StockIn(TestDb.Mats, 10, TestDb.User);
        await inv.StockIn(TestDb.Visor, 1, TestDb.User);

        var lines = new[]
        {
            new DocumentStockLine(TestDb.Mats, 2, null),
            new DocumentStockLine(TestDb.Visor, 3, null),
        };
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => inv.PostDocumentStock(lines, consume: true, TestDb.User));

        Assert.Contains("Rain Visor", ex.Message);
        Assert.Equal(10, await inv.GetStockOnHand(TestDb.Mats));
        Assert.Equal(1, await inv.GetStockOnHand(TestDb.Visor));
    }

    [Fact]
    public async Task A_document_checks_the_total_of_repeated_lines()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);
        await inv.StockIn(TestDb.Mats, 5, TestDb.User);

        // Two lines of 3 against 5 in stock: neither line is short, together they are.
        var lines = new[] { new DocumentStockLine(TestDb.Mats, 3, null), new DocumentStockLine(TestDb.Mats, 3, null) };

        await Assert.ThrowsAsync<InvalidOperationException>(() => inv.PostDocumentStock(lines, consume: true, TestDb.User));
    }

    [Fact]
    public async Task Reversing_a_document_puts_the_stock_back()
    {
        using var db = TestDb.Create();
        var (inv, _) = TestDb.Services(db);
        await inv.StockIn(TestDb.Tint, 1000, TestDb.User);
        var lines = new[] { new DocumentStockLine(TestDb.Tint, 2, UnitOfMeasure.Meter) };

        await inv.PostDocumentStock(lines, consume: true, TestDb.User,
            new StockTag(StockReasons.UsedOnJob, "JobOrder", 7, "JO-2026-0007"));
        Assert.Equal(800, await inv.GetStockOnHand(TestDb.Tint));

        await inv.PostDocumentStock(lines, consume: false, TestDb.User,
            new StockTag(StockReasons.JobReversed, "JobOrder", 7, "JO-2026-0007"));
        Assert.Equal(1000, await inv.GetStockOnHand(TestDb.Tint));

        var reasons = await db.TransactionInfos.Where(i => i.Reference == "JO-2026-0007").Select(i => i.Reason).ToListAsync();
        Assert.Equal(new[] { StockReasons.UsedOnJob, StockReasons.JobReversed }.OrderBy(r => r), reasons.OrderBy(r => r));
    }
}
