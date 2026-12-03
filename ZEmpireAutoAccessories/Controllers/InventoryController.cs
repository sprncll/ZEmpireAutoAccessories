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

        public InventoryController(
            IInventoryService inventoryService,
            IShadeStockService shadeStock,
            ApplicationDbContext context,
            ReorderLevels reorder)
        {
            _reorder = reorder;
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

            // Each product is low against its own reorder level - see
            // ReorderLevels. The row carries it, so the view needs no rule.
            var levels = await _reorder.All();
            foreach (var row in stockLevels)
            {
                row.ReorderLevel = ReorderLevels.Of(levels, row.ProductID);
                row.HasOwnReorderLevel = levels.ContainsKey(row.ProductID);
            }
            ViewData["CanSetReorder"] = await _reorder.Available();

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
        public async Task<IActionResult> SetReorderLevel(int productId, string? level, string? status, string? q)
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
                    return Back(productId, "index", status, q);
                }
                stored = roll ? UnitOfMeasure.ToBase(typed, UnitOfMeasure.Meter) : typed;
            }

            if (!await _reorder.Set(productId, stored))
            {
                TempData["InventoryError"] =
                    "Reorder levels can't be saved yet: run Database/AddReorderLevels.sql on this database first.";
                return Back(productId, "index", status, q);
            }

            TempData["Success"] = stored == null
                ? $"{name} is back on the default reorder level of {ReorderLevels.Default:0}."
                : $"{name} now counts as low at {(roll ? UnitOfMeasure.FromBase(stored.Value, UnitOfMeasure.Meter).ToString("0.##") + " m" : stored.Value.ToString("0") + " pcs")} or less.";
            return Back(productId, "index", status, q);
        }

        // id = ProductID
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var product = await _inventoryService.GetProduct(id.Value);
            if (product == null)
                return NotFound();

            ViewData["StockOnHand"] = await _inventoryService.GetStockOnHand(id.Value);
            ViewData["Transactions"] = await _inventoryService.GetTransactions(id.Value);
            ViewData["SoldByLength"] =
                (await _inventoryService.SoldByLength(new[] { id.Value })).Count > 0;

            return View(product);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StockIn(
            int productId, decimal quantity, string? unit, string? returnTo, string? status, string? q)
        {
            try
            {
                await _inventoryService.StockIn(productId, quantity, CurrentUserId, unit);
                TempData["Success"] = $"Stocked in {quantity:N2} {unit ?? "pcs"} of {await NameOf(productId)}.";
            }
            catch (Exception ex)
            {
                TempData["InventoryError"] = ex.Message;
            }

            return Back(productId, returnTo, status, q);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> StockOut(
            int productId, decimal quantity, string? unit, string? returnTo, string? status, string? q)
        {
            try
            {
                await _inventoryService.StockOut(productId, quantity, CurrentUserId, unit);
                TempData["Success"] = $"Stocked out {quantity:N2} {unit ?? "pcs"} of {await NameOf(productId)}.";
            }
            catch (Exception ex)
            {
                TempData["InventoryError"] = ex.Message;
            }

            return Back(productId, returnTo, status, q);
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

        /// <summary>Product name for the confirmation message.</summary>
        private async Task<string> NameOf(int productId) =>
            (await _inventoryService.GetProduct(productId))?.ProductName ?? "product";

        private string CurrentUserId =>
            User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    }
}