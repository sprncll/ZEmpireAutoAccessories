using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using ZEmpireAutoAccessories.Authorization;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Data;
using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Services;
using ZEmpireAutoAccessories.Services.Interfaces;

namespace ZEmpireAutoAccessories.Controllers
{
    [ModuleAuthorize("Inventory")]
    public class InventoryController : Controller
    {
        private readonly IInventoryService _inventoryService;
        private readonly IShadeStockService _shadeStock;
        private readonly ApplicationDbContext _context;
        private readonly ReorderLevels _reorder;
        private readonly StockLedger _ledger;

        public InventoryController(
            IInventoryService inventoryService,
            IShadeStockService shadeStock,
            ApplicationDbContext context,
            ReorderLevels reorder,
            StockLedger ledger)
        {
            _reorder = reorder;
            _ledger = ledger;
            _inventoryService = inventoryService;
            _shadeStock = shadeStock;
            _context = context;
        }

        // GET: Inventory/Shades
        //
        // What is left of each shade. The stock ledger cannot say - it records
        // a product and nothing finer - so this works it out from the last
        // stock count and the document lines since. See ShadeStockService.
        public async Task<IActionResult> Shades()
        {
            return View(await _shadeStock.Build());
        }

        public async Task<IActionResult> Index(string? status, string? q, int? focus = null)
        {
            // The row a movement was just made on, so the list can put the
            // cursor back where it was.
            ViewData["Focus"] = focus;

            var stockLevels = await BuildRows();
            ViewData["CanSetReorder"] = await _reorder.Available();
            ViewData["LedgerReady"] = await _ledger.Available();

            // The tiles across the top: what the shelf is worth and what
            // needs ordering, over everything rather than what is filtered.
            ViewData["StockValue"] = stockLevels.Sum(r => r.Value ?? 0);
            ViewData["Uncosted"] = stockLevels.Count(r => r.UnitCost == null && r.StockOnHand > 0);
            ViewData["ToOrder"] = stockLevels.Count(r => r.SuggestedOrder > 0);
            ViewData["ToOrderValue"] = stockLevels.Sum(r =>
                r.UnitCost * (r.SoldByLength ? r.SuggestedOrder / 100m : r.SuggestedOrder) ?? 0);
            var today = PhTime.Now.Date;
            ViewData["MovedToday"] = await _context.InventoryTransactions.CountAsync(t => t.TransactionDate >= today);

            // Counts come off the whole list, before any filtering, so the
            // tabs still say how much needs attention while you are looking
            // at one of them.
            ViewData["CountAll"] = stockLevels.Count;
            ViewData["CountOut"] = stockLevels.Count(s => s.StockOnHand <= 0);
            ViewData["CountLow"] = stockLevels.Count(s => ReorderLevels.IsLow(s.StockOnHand, s.ReorderLevel));
            ViewData["CountIn"] = stockLevels.Count(s => s.StockOnHand > s.ReorderLevel);

            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                stockLevels = stockLevels
                    .Where(s => s.ProductName.Contains(term, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrEmpty(status))
            {
                stockLevels = status switch
                {
                    "OutOfStock" => stockLevels.Where(s => s.StockOnHand <= 0).ToList(),
                    "LowStock" => stockLevels.Where(s => ReorderLevels.IsLow(s.StockOnHand, s.ReorderLevel)).ToList(),
                    "InStock" => stockLevels.Where(s => s.StockOnHand > s.ReorderLevel).ToList(),
                    _ => stockLevels
                };
            }

            ViewData["Status"] = status;
            ViewData["Search"] = q;

            return View(stockLevels);
        }

        /// <summary>
        /// The list, grouped the way the shelves are: by category, then by
        /// name. Each row knows the unit it is measured in, so the column can
        /// read "4.32 m" or "100 pcs" rather than a bare number whose meaning
        /// depends on the product.
        /// </summary>
        private async Task<List<InventoryRow>> BuildRows()
        {
            var rows = await BuildBareRows();

            // Each product is low against its own reorder level - see
            // ReorderLevels - valued at its own cost, and paced by its own
            // use. The row carries all three, so the views need no rules.
            var levels = await _reorder.All();
            var costs = await _ledger.Costs();
            var use = await _ledger.DailyUse();
            foreach (var row in rows)
            {
                row.ReorderLevel = ReorderLevels.Of(levels, row.ProductID);
                row.HasOwnReorderLevel = levels.ContainsKey(row.ProductID);
                row.UnitCost = costs.TryGetValue(row.ProductID, out var c) ? c : null;
                row.DailyUse = use.TryGetValue(row.ProductID, out var u) ? u : 0;
            }
            return rows;
        }

        private async Task<List<InventoryRow>> BuildBareRows()
        {
            var levels = await _inventoryService.GetStockLevels();

            var products = await _context.Products
                .Include(p => p.Category)
                .ToDictionaryAsync(p => p.ProductID,
                    p => new { p.CategoryID, p.Category.CategoryName });

            return levels
                .Select(l =>
                {
                    var category = products.TryGetValue(l.ProductID, out var c) ? c : null;
                    var categoryName = category?.CategoryName;
                    return new InventoryRow
                    {
                        ProductID = l.ProductID,
                        ProductName = l.ProductName,
                        // Grouped under the canonical name, so "Paint
                        // Protection" and "Paint Protection Film" are one
                        // band rather than two.
                        CategoryName = ProductCategories.Canonical(categoryName),
                        StockOnHand = l.StockOnHand ?? 0,
                        SoldByLength = UnitOfMeasure.ForProduct(
                            l.ProductID, category?.CategoryID ?? 0, categoryName)
                    };
                })
                .OrderBy(r => r.CategoryName)
                .ThenBy(r => r.ProductName)
                .ToList();
        }

        // POST: Inventory/SetReorderLevel
        //
        // Where this product counts as running low. Typed in pieces, or in
        // metres for film sold by length (kept in centimetres, the stock
        // unit). Blank puts it back on the default.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetReorderLevel(int productId, string? level, string? status, string? q, string? returnTo = "index")
        {
            var name = await NameOf(productId);
            var roll = (await _inventoryService.SoldByLength(new[] { productId })).Count > 0;

            decimal? stored = null;
            if (!string.IsNullOrWhiteSpace(level))
            {
                if (!decimal.TryParse(level.Trim(), System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture, out var typed)
                    || typed < 0 || typed > 100000 || (!roll && typed != decimal.Truncate(typed)))
                {
                    TempData["InventoryError"] = roll
                        ? $"The reorder level for {name} is a length in metres, 0 or more."
                        : $"The reorder level for {name} is a whole number of pieces, 0 or more.";
                    return Back(productId, returnTo, status, q);
                }
                stored = roll ? UnitOfMeasure.ToBase(typed, UnitOfMeasure.Meter) : typed;
            }

            if (!await _reorder.Set(productId, stored))
            {
                TempData["InventoryError"] =
                    "Reorder levels can't be saved yet: run Database/AddReorderLevels.sql on this database first.";
                return Back(productId, returnTo, status, q);
            }

            TempData["Success"] = stored == null
                ? $"{name} is back on the default reorder level of {ReorderLevels.Default:0}."
                : $"{name} now counts as low at {(roll ? UnitOfMeasure.FromBase(stored.Value, UnitOfMeasure.Meter).ToString("0.##") + " m" : stored.Value.ToString("0") + " pcs")} or less.";
            return Back(productId, returnTo, status, q);
        }

        // GET: Inventory/Details/5 - one product: what is left, what it is
        // worth, how fast it goes, and every movement with the balance after.
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var product = await _context.Products.AsNoTracking()
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.ProductID == id.Value);
            if (product == null)
                return NotFound();

            var row = (await BuildRows()).FirstOrDefault(r => r.ProductID == id.Value)
                      ?? new InventoryRow
                      {
                          ProductID = product.ProductID,
                          ProductName = product.ProductName,
                          CategoryName = ProductCategories.Canonical(product.Category?.CategoryName),
                          SoldByLength = (await _inventoryService.SoldByLength(new[] { product.ProductID })).Count > 0
                      };

            ViewData["Row"] = row;
            ViewData["History"] = await _ledger.History(id.Value);
            ViewData["LedgerReady"] = await _ledger.Available();
            ViewData["CanSetReorder"] = await _reorder.Available();
            ViewData["LastSupplier"] = (await _ledger.LastSuppliers()).TryGetValue(id.Value, out var last)
                ? last.SupplierName + " · " + last.Date.ToString("MMM d, yyyy")
                : null;

            return View(product);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> StockIn(
            int productId, decimal quantity, string? unit, string? reason, string? note, string? unitCost,
            string? returnTo, string? status, string? q) =>
            Move("IN", productId, quantity, unit, reason, note, unitCost, returnTo, status, q);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> StockOut(
            int productId, decimal quantity, string? unit, string? reason, string? note,
            string? returnTo, string? status, string? q) =>
            Move("OUT", productId, quantity, unit, reason, note, null, returnTo, status, q);

        // POST: Inventory/Record - the product page's form, which picks the
        // direction with a switch rather than with two buttons.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Record(
            int productId, string? direction, decimal quantity, string? unit, string? reason, string? note, string? unitCost) =>
            Move(direction == "OUT" ? "OUT" : "IN", productId, quantity, unit, reason, note,
                direction == "OUT" ? null : unitCost, null, null, null);

        /// <summary>
        /// A movement typed by hand, with why. A reason that can't be picked
        /// for this direction - "Delivery" on a stock-out, or a document's
        /// own reason like "Used on job" that only a job order writes - is
        /// recorded as Other rather than refused: the stock still moved.
        /// </summary>
        private async Task<IActionResult> Move(
            string direction, int productId, decimal quantity, string? unit, string? reason, string? note,
            string? unitCost, string? returnTo, string? status, string? q)
        {
            var name = await NameOf(productId);
            var roll = (await _inventoryService.SoldByLength(new[] { productId })).Count > 0;

            if (!StockReasons.CanPick(reason, direction))
                reason = StockReasons.Other;

            decimal? cost = null;
            // Only someone who may see costs may set one.
            if (!AppRoles.CanSeeCosts(User))
                unitCost = null;
            if (direction == "IN" && !string.IsNullOrWhiteSpace(unitCost))
            {
                if (!TryMoney(unitCost, out var parsed))
                {
                    TempData["InventoryError"] = $"The unit cost for {name} should be an amount in pesos, 0 or more.";
                    return Back(productId, returnTo, status, q);
                }
                cost = parsed;
            }

            try
            {
                var tag = new StockTag(reason!, Note: note, UnitCost: cost);
                if (direction == "IN")
                    await _inventoryService.StockIn(productId, quantity, CurrentUserId, unit, tag);
                else
                    await _inventoryService.StockOut(productId, quantity, CurrentUserId, unit, tag);

                // A delivery's cost is the product's cost from now on.
                if (cost != null)
                    await _ledger.SetCost(productId, cost);

                var amount = $"{quantity:0.##} {(roll ? unit ?? "cm" : quantity == 1 ? "pc" : "pcs")}";
                TempData["Success"] = direction == "IN"
                    ? $"Stocked in {amount} of {name} ({StockReasons.LabelOf(reason).ToLowerInvariant()})."
                    : $"Stocked out {amount} of {name} ({StockReasons.LabelOf(reason).ToLowerInvariant()}).";
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or KeyNotFoundException)
            {
                TempData["InventoryError"] = ex.Message;
            }

            return Back(productId, returnTo, status, q);
        }

        // POST: Inventory/SetCost - what one piece (or one metre of film)
        // costs the shop. Blank clears it.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [AdminOnly]
        public async Task<IActionResult> SetCost(int productId, string? unitCost, string? returnTo, string? status, string? q)
        {
            var name = await NameOf(productId);
            decimal? cost = null;
            if (!string.IsNullOrWhiteSpace(unitCost))
            {
                if (!TryMoney(unitCost, out var parsed))
                {
                    TempData["InventoryError"] = $"The unit cost for {name} should be an amount in pesos, 0 or more.";
                    return Back(productId, returnTo, status, q);
                }
                cost = parsed;
            }

            if (!await _ledger.SetCost(productId, cost))
            {
                TempData["InventoryError"] = "Costs can't be saved yet: run Database/AddStockLedger.sql on this database first.";
                return Back(productId, returnTo, status, q);
            }

            TempData["Success"] = cost == null
                ? $"Cleared the unit cost of {name}."
                : $"{name} now costs {Money.Peso(cost.Value)} a {((await _inventoryService.SoldByLength(new[] { productId })).Count > 0 ? "metre" : "piece")}.";
            return Back(productId, returnTo, status, q);
        }

        // GET: Inventory/Movements - every movement of every product, why it
        // happened and what it was worth, narrowed however is needed.
        public async Task<IActionResult> Movements(
            DateTime? from, DateTime? to, string? dir, string? reason, string? q,
            int? productId, int? supplierId, int? page, string? export)
        {
            // A month back by default: the screen opens on what is recent,
            // not on five years of ledger.
            var today = PhTime.Now.Date;
            from ??= today.AddDays(-30);
            to ??= today;
            if (to < from) (from, to) = (to, from);

            var filter = new MovementFilter
            {
                From = from, To = to,
                Direction = dir is "IN" or "OUT" ? dir : null,
                Reason = string.IsNullOrWhiteSpace(reason) ? null : reason,
                Search = q, ProductId = productId, SupplierId = supplierId
            };

            var rows = await _ledger.Movements(filter);

            if (export == "csv")
                return Csv(rows, from.Value, to.Value, AppRoles.CanSeeCosts(User));

            ViewData["From"] = from.Value;
            ViewData["To"] = to.Value;
            ViewData["Dir"] = filter.Direction;
            ViewData["Reason"] = filter.Reason;
            ViewData["Search"] = q;
            ViewData["ProductId"] = productId;
            ViewData["SupplierId"] = supplierId;
            ViewData["LedgerReady"] = await _ledger.Available();

            ViewData["InCount"] = rows.Count(r => r.IsIn);
            ViewData["OutCount"] = rows.Count(r => !r.IsIn);
            ViewData["InValue"] = rows.Where(r => r.IsIn).Sum(r => r.Value ?? 0);
            ViewData["OutValue"] = rows.Where(r => !r.IsIn).Sum(r => r.Value ?? 0);
            ViewData["UsedCount"] = rows.Count(r => r.Reason is StockReasons.UsedOnJob or StockReasons.Sold);
            ViewData["LossCount"] = rows.Count(r => r.Reason == StockReasons.Damaged);
            ViewData["LossValue"] = rows.Where(r => r.Reason == StockReasons.Damaged).Sum(r => r.Value ?? 0);
            ViewData["UsedValue"] = rows.Where(r => r.Reason is StockReasons.UsedOnJob or StockReasons.Sold).Sum(r => r.Value ?? 0);
            ViewData["ProductName"] = productId != null ? await NameOf(productId.Value) : null;
            ViewData["SupplierName"] = supplierId != null && await _ledger.Available()
                ? await _context.Suppliers.Where(s => s.SupplierID == supplierId).Select(s => s.SupplierName).FirstOrDefaultAsync()
                : null;

            return View(rows.ToPage(page, ViewData));
        }

        private FileContentResult Csv(List<StockMovementRow> rows, DateTime from, DateTime to, bool withCosts)
        {
            static string Cell(object? v)
            {
                var text = Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture) ?? "";
                // A cell that starts like a formula is read as one by Excel.
                // A negative quantity is a number, not a formula.
                if (text.Length > 0 && "=+-@".Contains(text[0])
                    && !decimal.TryParse(text, System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture, out _))
                    text = "'" + text;
                return text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0
                    ? "\"" + text.Replace("\"", "\"\"") + "\""
                    : text;
            }

            var sb = new System.Text.StringBuilder();
            object Skip = new();
            sb.AppendLine(withCosts
                ? "Date,Product,Category,Direction,Reason,Quantity,Unit,Unit cost,Value,Reference,Supplier,Note,Recorded by"
                : "Date,Product,Category,Direction,Reason,Quantity,Unit,Reference,Supplier,Note,Recorded by");
            foreach (var r in rows)
            {
                var qty = r.SoldByLength ? r.Quantity / 100m : r.Quantity;
                sb.AppendLine(string.Join(",", new object?[]
                {
                    r.Date.ToString("yyyy-MM-dd HH:mm"), r.ProductName, r.CategoryName,
                    r.IsIn ? "IN" : "OUT", StockReasons.LabelOf(r.Reason),
                    (r.IsIn ? qty : -qty).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
                    r.SoldByLength ? "m" : "pcs",
                    withCosts ? r.UnitCost?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : Skip,
                    withCosts ? r.Value?.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : Skip,
                    r.Reference, r.SupplierName, r.Note, r.User
                }.Where(v => !ReferenceEquals(v, Skip)).Select(Cell)));
            }

            // With a BOM so Excel opens it as UTF-8 and the peso sign and
            // accented names come through.
            var bytes = System.Text.Encoding.UTF8.GetPreamble()
                .Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            return File(bytes, "text/csv", $"stock-movements-{from:yyyyMMdd}-{to:yyyyMMdd}.csv");
        }

        // GET: Inventory/Reorder - what to order, from whom, and roughly what
        // it will cost: everything at or under its reorder level, with an
        // amount that covers the next month at the pace it has been going.
        public async Task<IActionResult> Reorder()
        {
            var rows = await BuildRows();
            var last = await _ledger.LastSuppliers();

            var list = rows
                .Where(r => r.SuggestedOrder > 0)
                .Select(r =>
                {
                    var hasLast = last.TryGetValue(r.ProductID, out var l);
                    return new ReorderSuggestion
                    {
                        ProductID = r.ProductID,
                        ProductName = r.ProductName,
                        CategoryName = r.CategoryName,
                        SoldByLength = r.SoldByLength,
                        StockOnHand = r.StockOnHand,
                        ReorderLevel = r.ReorderLevel,
                        DailyUse = r.DailyUse,
                        DaysLeft = r.DaysLeft,
                        SuggestedOrder = r.SuggestedOrder,
                        UnitCost = r.UnitCost,
                        LastSupplierID = hasLast ? l.SupplierID : null,
                        LastSupplierName = hasLast ? l.SupplierName : null,
                        LastDelivered = hasLast ? l.Date : null
                    };
                })
                .OrderBy(r => r.LastSupplierName == null)
                .ThenBy(r => r.LastSupplierName)
                .ThenBy(r => r.StockOnHand > 0)
                .ThenBy(r => r.DaysLeft ?? decimal.MaxValue)
                .ThenBy(r => r.ProductName)
                .ToList();

            ViewData["LedgerReady"] = await _ledger.Available();
            return View(list);
        }

        /// <summary>
        /// Stock can be moved from the product screen or straight from a row
        /// on the list. Go back to whichever it was, keeping the filter and
        /// search so a run of restocking doesn't lose your place.
        /// </summary>
        private IActionResult Back(int productId, string? returnTo, string? status, string? q) =>
            returnTo == "index"
                // Which row it was, so the list can put the cursor back in
                // it. Taking in a delivery is ten movements one after
                // another, and hunting down the same row each time - after a
                // reload that has forgotten where you were - is most of the
                // work.
                ? RedirectToAction(nameof(Index), new { status, q, focus = productId })
                : RedirectToAction(nameof(Details), new { id = productId });

        internal static bool TryMoney(string text, out decimal value) =>
            decimal.TryParse(text.Trim().Replace(",", "").TrimStart('₱').Trim(),
                System.Globalization.NumberStyles.Number,
                System.Globalization.CultureInfo.InvariantCulture, out value)
            && value >= 0 && value <= 100_000_000;

        /// <summary>Product name for the confirmation message.</summary>
        private async Task<string> NameOf(int productId) =>
            (await _inventoryService.GetProduct(productId))?.ProductName ?? "product";

        private string CurrentUserId =>
            User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    }
}