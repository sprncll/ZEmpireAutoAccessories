using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Services
{
    /// <summary>What the Stock Movements screen is narrowed to.</summary>
    public class MovementFilter
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? ProductId { get; set; }
        public int? SupplierId { get; set; }
        public int? DeliveryId { get; set; }

        /// <summary>"IN", "OUT" or null for both.</summary>
        public string? Direction { get; set; }

        /// <summary>A StockReasons code, "none" for movements with no reason on record, or null for any.</summary>
        public string? Reason { get; set; }

        public string? Search { get; set; }
    }

    /// <summary>
    /// The why behind every stock movement, and what stock is worth.
    ///
    /// inv.InventoryTransaction says how much went in or out of what, and
    /// nothing else. Database/AddStockLedger.sql adds a row beside each
    /// movement - the reason, the document it came from, a note, the unit
    /// cost at the time - plus each product's current cost, suppliers and
    /// deliveries. Every place that moves stock tags the movement here.
    ///
    /// Until the script is run, <see cref="Available"/> is false: tags are
    /// dropped, costs are empty, and stock moves exactly as it did before.
    /// </summary>
    public class StockLedger
    {
        private readonly ApplicationDbContext _context;
        private readonly SchemaStatus _schema;
        private Dictionary<int, decimal>? _costs;

        public StockLedger(ApplicationDbContext context, SchemaStatus schema)
        {
            _context = context;
            _schema = schema;
        }

        public Task<bool> Available() => _schema.Has(_context, SchemaStatus.StockLedger);

        /// <summary>
        /// Records why a new movement is being made. Call it after adding the
        /// transaction and before SaveChanges - both are written together.
        /// A movement that leaves with no cost of its own carries the
        /// product's current cost, so what was used can be valued later even
        /// after the price from the supplier changes.
        /// </summary>
        public async Task Tag(InventoryTransaction transaction, StockTag tag)
        {
            if (!await Available())
                return;

            var cost = tag.UnitCost;
            if (cost == null)
            {
                var costs = await Costs();
                if (costs.TryGetValue(transaction.ProductID, out var current))
                    cost = current;
            }

            _context.TransactionInfos.Add(new TransactionInfo
            {
                Transaction = transaction,
                Reason = Clip(tag.Reason, 30) ?? StockReasons.Other,
                DocumentKind = Clip(tag.DocumentKind, 20),
                DocumentID = tag.DocumentID,
                Reference = Clip(tag.Reference, 60),
                Note = Clip(tag.Note, 250),
                UnitCost = cost,
                DeliveryID = tag.DeliveryID
            });
        }

        // ---- cost ---------------------------------------------------------

        /// <summary>Each product's current unit cost (per piece, or per metre for roll goods).</summary>
        public async Task<Dictionary<int, decimal>> Costs()
        {
            if (_costs != null)
                return _costs;
            if (!await Available())
                return _costs = new Dictionary<int, decimal>();

            return _costs = await _context.ProductCosts.AsNoTracking()
                .ToDictionaryAsync(c => c.ProductID, c => c.UnitCost);
        }

        /// <summary>Sets or clears a product's unit cost. False when the script has not been run.</summary>
        public async Task<bool> SetCost(int productId, decimal? unitCost)
        {
            if (!await Available())
                return false;

            var row = await _context.ProductCosts.FindAsync(productId);
            if (unitCost == null)
            {
                if (row != null)
                    _context.ProductCosts.Remove(row);
            }
            else if (row == null)
            {
                _context.ProductCosts.Add(new ProductCost
                {
                    ProductID = productId, UnitCost = unitCost.Value, UpdatedAt = PhTime.Now
                });
            }
            else
            {
                row.UnitCost = unitCost.Value;
                row.UpdatedAt = PhTime.Now;
            }

            await _context.SaveChangesAsync();
            _costs = null;
            return true;
        }

        /// <summary>What stock on hand is worth: cm are valued per metre.</summary>
        public static decimal? ValueOf(decimal stockOnHand, bool soldByLength, decimal? unitCost) =>
            unitCost == null ? null
                : Math.Max(0, soldByLength ? stockOnHand / 100m : stockOnHand) * unitCost.Value;

        // ---- reading the ledger -------------------------------------------

        /// <summary>
        /// Movements, newest first, with their reason where one was recorded.
        /// </summary>
        public async Task<List<StockMovementRow>> Movements(MovementFilter f, int? take = null)
        {
            var available = await Available();

            var q = _context.InventoryTransactions.AsNoTracking().AsQueryable();

            if (f.From != null) q = q.Where(t => t.TransactionDate >= f.From.Value.Date);
            if (f.To != null) q = q.Where(t => t.TransactionDate < f.To.Value.Date.AddDays(1));
            if (f.ProductId != null) q = q.Where(t => t.ProductID == f.ProductId);
            if (f.Direction is "IN" or "OUT") q = q.Where(t => t.TransactionType == f.Direction);
            var term = string.IsNullOrWhiteSpace(f.Search) ? null : f.Search.Trim();

            List<StockMovementRow> rows;

            if (available)
            {
                var joined =
                    from t in q
                    join i in _context.TransactionInfos on t.InventoryTransactionID equals i.InventoryTransactionID into infos
                    from i in infos.DefaultIfEmpty()
                    select new { t, i };

                if (f.Reason == "none") joined = joined.Where(x => x.i == null);
                else if (!string.IsNullOrEmpty(f.Reason)) joined = joined.Where(x => x.i != null && x.i.Reason == f.Reason);
                if (f.DeliveryId != null) joined = joined.Where(x => x.i != null && x.i.DeliveryID == f.DeliveryId);
                if (f.SupplierId != null) joined = joined.Where(x => x.i != null && x.i.Delivery != null && x.i.Delivery.SupplierID == f.SupplierId);
                if (term != null)
                    // A product, a document number, a note or a supplier.
                    joined = joined.Where(x => x.t.Product.ProductName.Contains(term)
                        || (x.i != null && ((x.i.Reference != null && x.i.Reference.Contains(term))
                                            || (x.i.Note != null && x.i.Note.Contains(term))
                                            || (x.i.Delivery != null && x.i.Delivery.Supplier != null
                                                && x.i.Delivery.Supplier.SupplierName.Contains(term)))));

                var ordered = joined
                    .OrderByDescending(x => x.t.TransactionDate)
                    .ThenByDescending(x => x.t.InventoryTransactionID);

                var page = take != null ? ordered.Take(take.Value) : ordered;

                rows = await page.Select(x => new StockMovementRow
                {
                    TransactionID = x.t.InventoryTransactionID,
                    Date = x.t.TransactionDate,
                    ProductID = x.t.ProductID,
                    ProductName = x.t.Product.ProductName,
                    CategoryName = x.t.Product.Category.CategoryName,
                    IsIn = x.t.TransactionType == "IN",
                    Quantity = x.t.Quantity,
                    User = x.t.User.UserName ?? "",
                    Reason = x.i != null ? x.i.Reason : null,
                    DocumentKind = x.i != null ? x.i.DocumentKind : null,
                    DocumentID = x.i != null ? x.i.DocumentID : null,
                    Reference = x.i != null ? x.i.Reference : null,
                    Note = x.i != null ? x.i.Note : null,
                    UnitCost = x.i != null ? x.i.UnitCost : null,
                    DeliveryID = x.i != null ? x.i.DeliveryID : null,
                    SupplierName = x.i != null && x.i.Delivery != null && x.i.Delivery.Supplier != null
                        ? x.i.Delivery.Supplier.SupplierName : null
                }).ToListAsync();
            }
            else
            {
                // Before the script: nothing but the bare movement to show,
                // and a reason filter can only match "not recorded".
                if (!string.IsNullOrEmpty(f.Reason) && f.Reason != "none" || f.DeliveryId != null || f.SupplierId != null)
                    return new List<StockMovementRow>();
                if (term != null)
                    q = q.Where(t => t.Product.ProductName.Contains(term));

                var ordered = q.OrderByDescending(t => t.TransactionDate).ThenByDescending(t => t.InventoryTransactionID);
                var page = take != null ? ordered.Take(take.Value) : ordered;

                rows = await page.Select(t => new StockMovementRow
                {
                    TransactionID = t.InventoryTransactionID,
                    Date = t.TransactionDate,
                    ProductID = t.ProductID,
                    ProductName = t.Product.ProductName,
                    CategoryName = t.Product.Category.CategoryName,
                    IsIn = t.TransactionType == "IN",
                    Quantity = t.Quantity,
                    User = t.User.UserName ?? ""
                }).ToListAsync();
            }

            await MarkRollGoods(rows);
            return rows;
        }

        /// <summary>A product's whole history, newest first, with the balance after each movement.</summary>
        public async Task<List<StockMovementRow>> History(int productId)
        {
            var rows = await Movements(new MovementFilter { ProductId = productId });

            // Oldest first to run the balance, then back to newest first.
            decimal balance = 0;
            for (var i = rows.Count - 1; i >= 0; i--)
            {
                balance += rows[i].Signed;
                rows[i].Balance = balance;
            }
            return rows;
        }

        private async Task MarkRollGoods(List<StockMovementRow> rows)
        {
            var ids = rows.Select(r => r.ProductID).Distinct().ToList();
            if (ids.Count == 0)
                return;

            var products = await _context.Products.AsNoTracking()
                .Where(p => ids.Contains(p.ProductID))
                .Select(p => new { p.ProductID, p.CategoryID, p.Category.CategoryName })
                .ToListAsync();

            var roll = products
                .Where(p => UnitOfMeasure.ForProduct(p.ProductID, p.CategoryID, p.CategoryName))
                .Select(p => p.ProductID)
                .ToHashSet();

            foreach (var r in rows)
            {
                r.SoldByLength = roll.Contains(r.ProductID);
                r.CategoryName = ProductCategories.Canonical(r.CategoryName);
            }
        }

        // ---- pace and reordering ------------------------------------------

        /// <summary>How many days of use the pace is worked out over.</summary>
        public const int UsageDays = 60;

        /// <summary>How many days of stock a suggested order aims to cover beyond the reorder level.</summary>
        public const int CoverDays = 30;

        /// <summary>
        /// How much each product uses a day, in its stock unit, over the last
        /// <see cref="UsageDays"/> days. Counted from movements that use stock
        /// up; before the script, every stock-out counts.
        /// </summary>
        public async Task<Dictionary<int, decimal>> DailyUse()
        {
            var since = PhTime.Now.Date.AddDays(-UsageDays);
            var outs = _context.InventoryTransactions.AsNoTracking()
                .Where(t => t.TransactionType == "OUT" && t.TransactionDate >= since);

            Dictionary<int, decimal> used;
            if (await Available())
            {
                var consumption = StockReasons.Consumption.ToList();
                used = await (
                        from t in outs
                        join i in _context.TransactionInfos on t.InventoryTransactionID equals i.InventoryTransactionID into infos
                        from i in infos.DefaultIfEmpty()
                        // A count correction is not use, and a return to the
                        // supplier is not the shop's pace either.
                        where i == null || consumption.Contains(i.Reason)
                        group t by t.ProductID into g
                        select new { ProductID = g.Key, Qty = g.Sum(t => t.Quantity) })
                    .ToDictionaryAsync(x => x.ProductID, x => x.Qty);
            }
            else
            {
                used = await outs.GroupBy(t => t.ProductID)
                    .Select(g => new { ProductID = g.Key, Qty = g.Sum(t => t.Quantity) })
                    .ToDictionaryAsync(x => x.ProductID, x => x.Qty);
            }

            return used.ToDictionary(kv => kv.Key, kv => kv.Value / UsageDays);
        }

        /// <summary>The supplier each product last came from, and when.</summary>
        public async Task<Dictionary<int, (int SupplierID, string SupplierName, DateTime Date)>> LastSuppliers()
        {
            if (!await Available())
                return new();

            var rows = await (
                    from i in _context.TransactionInfos
                    where i.DeliveryID != null && i.Delivery!.SupplierID != null
                    select new
                    {
                        i.Transaction.ProductID,
                        SupplierID = i.Delivery!.SupplierID!.Value,
                        i.Delivery.Supplier!.SupplierName,
                        i.Delivery.DeliveryDate,
                        i.DeliveryID
                    })
                .AsNoTracking()
                .ToListAsync();

            return rows
                .GroupBy(r => r.ProductID)
                .ToDictionary(g => g.Key, g =>
                {
                    var last = g.OrderByDescending(r => r.DeliveryDate).ThenByDescending(r => r.DeliveryID).First();
                    return (last.SupplierID, last.SupplierName, last.DeliveryDate);
                });
        }

        /// <summary>
        /// What to order to get back above the reorder level with
        /// <see cref="CoverDays"/> days to spare at the current pace. Pieces
        /// are rounded up to whole ones, film to whole metres.
        /// </summary>
        public static decimal Suggest(decimal stock, decimal level, decimal dailyUse, bool soldByLength)
        {
            var target = level + dailyUse * CoverDays;
            // Something that is low but never used still wants topping up to
            // a little above its level, or it sits on the line forever.
            if (dailyUse == 0) target = level > 0 ? level * 2 : 0;

            var need = target - stock;
            if (need <= 0 || stock > level) return 0;

            return soldByLength
                ? Math.Ceiling(need / 100m) * 100m
                : Math.Ceiling(need);
        }

        public static decimal? DaysLeft(decimal stock, decimal dailyUse) =>
            dailyUse <= 0 ? null : Math.Max(0, stock) / dailyUse;

        private static string? Clip(string? s, int max)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            s = s.Trim();
            return s.Length > max ? s[..max] : s;
        }
    }
}
