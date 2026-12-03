using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Authorization;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;
using ZEmpireAutoAccessories.Services.Interfaces;

namespace ZEmpireAutoAccessories.Controllers
{
    /// <summary>
    /// Taking a supplier's delivery into stock in one go: one receipt, many
    /// products, each with what it cost. Every line is an ordinary stock-in
    /// tagged with the delivery, so it shows on the product's history and on
    /// Stock Movements like any other. Needs Database/AddStockLedger.sql.
    /// </summary>
    [ModuleAuthorize("Inventory")]
    public class DeliveryController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly StockLedger _ledger;
        private readonly IInventoryService _inventory;
        private readonly ReorderLevels _reorder;

        public DeliveryController(ApplicationDbContext context, StockLedger ledger,
            IInventoryService inventory, ReorderLevels reorder)
        {
            _context = context;
            _ledger = ledger;
            _inventory = inventory;
            _reorder = reorder;
        }

        public sealed record DeliverySummary(
            int DeliveryID, string Number, DateTime Date, int? SupplierID, string? SupplierName,
            string? ReferenceNo, int Lines, decimal Total, string User);

        /// <summary>Deliveries with their line count and cost, newest first.</summary>
        internal static async Task<List<DeliverySummary>> Summaries(
            ApplicationDbContext context, IQueryable<Delivery> deliveries,
            Func<IEnumerable<int>, Task<HashSet<int>>> rollGoods)
        {
            var heads = await deliveries.AsNoTracking()
                .OrderByDescending(d => d.DeliveryDate).ThenByDescending(d => d.DeliveryID)
                .Select(d => new
                {
                    d.DeliveryID, d.DeliveryDate, d.SupplierID,
                    SupplierName = d.Supplier != null ? d.Supplier.SupplierName : null,
                    d.ReferenceNo, User = d.User.UserName
                })
                .ToListAsync();

            var ids = heads.Select(h => h.DeliveryID).ToList();
            var lines = await context.TransactionInfos.AsNoTracking()
                .Where(i => i.DeliveryID != null && ids.Contains(i.DeliveryID.Value))
                .Select(i => new { DeliveryID = i.DeliveryID!.Value, i.Transaction.ProductID, i.Transaction.Quantity, i.UnitCost })
                .ToListAsync();
            var roll = await rollGoods(lines.Select(l => l.ProductID));

            var byDelivery = lines.GroupBy(l => l.DeliveryID).ToDictionary(g => g.Key, g => (
                Count: g.Count(),
                Total: g.Sum(l => (l.UnitCost ?? 0) * (roll.Contains(l.ProductID) ? l.Quantity / 100m : l.Quantity))));

            return heads.Select(h => new DeliverySummary(
                h.DeliveryID, $"DL-{h.DeliveryDate:yyyy}-{h.DeliveryID:D5}", h.DeliveryDate, h.SupplierID, h.SupplierName,
                h.ReferenceNo,
                byDelivery.TryGetValue(h.DeliveryID, out var b) ? b.Count : 0,
                byDelivery.TryGetValue(h.DeliveryID, out var b2) ? b2.Total : 0,
                h.User ?? "")).ToList();
        }

        public async Task<IActionResult> Index(int? supplierId, string? q, int? page)
        {
            if (!await _ledger.Available())
                return View("~/Views/Supplier/NeedsScript.cshtml");

            var query = _context.Deliveries.AsQueryable();
            if (supplierId != null) query = query.Where(d => d.SupplierID == supplierId);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(d => (d.ReferenceNo != null && d.ReferenceNo.Contains(term))
                                         || (d.Supplier != null && d.Supplier.SupplierName.Contains(term)));
            }

            var all = await Summaries(_context, query, _inventory.SoldByLength);

            ViewData["Search"] = q;
            ViewData["SupplierId"] = supplierId;
            ViewData["Suppliers"] = await _context.Suppliers.AsNoTracking().OrderBy(s => s.SupplierName)
                .Select(s => new { s.SupplierID, s.SupplierName }).ToDictionaryAsync(s => s.SupplierID, s => s.SupplierName);
            var monthStart = new DateTime(PhTime.Now.Year, PhTime.Now.Month, 1);
            ViewData["MonthTotal"] = all.Where(d => d.Date >= monthStart).Sum(d => d.Total);
            ViewData["MonthCount"] = all.Count(d => d.Date >= monthStart);

            return View(all.ToPage(page, ViewData));
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (!await _ledger.Available())
                return View("~/Views/Supplier/NeedsScript.cshtml");
            if (id == null)
                return NotFound();

            var delivery = await _context.Deliveries.AsNoTracking()
                .Include(d => d.Supplier).Include(d => d.User)
                .FirstOrDefaultAsync(d => d.DeliveryID == id);
            if (delivery == null)
                return NotFound();

            var lines = await _ledger.Movements(new MovementFilter { DeliveryId = id });
            ViewData["Lines"] = lines.OrderBy(l => l.TransactionID).ToList();
            return View(delivery);
        }

        /// <summary>One product the delivery screen can take in.</summary>
        public sealed record ProductChoice(
            int ProductID, string ProductName, string CategoryName, bool SoldByLength, decimal? UnitCost, decimal StockOnHand);

        /// <summary>A line the screen opens with - from the reorder list, or posted back with a problem.</summary>
        public sealed record DraftLine(int ProductID, string Quantity, string Unit, string UnitCost);

        // GET: Delivery/Create?supplierId=3&products=12,14
        //
        // From the reorder list, "Receive" opens with that supplier picked and
        // its products already listed at the suggested amounts.
        public async Task<IActionResult> Create(int? supplierId, string? products)
        {
            if (!await _ledger.Available())
                return View("~/Views/Supplier/NeedsScript.cshtml");

            var choices = await Choices();
            var draft = new List<DraftLine>();

            if (!string.IsNullOrWhiteSpace(products))
            {
                var wanted = products.Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => int.TryParse(x, out var n) ? n : 0).Where(n => n > 0).Distinct().ToList();
                var levels = await _reorder.All();
                var use = await _ledger.DailyUse();
                foreach (var pid in wanted)
                {
                    var c = choices.FirstOrDefault(x => x.ProductID == pid);
                    if (c == null) continue;
                    var suggest = StockLedger.Suggest(c.StockOnHand, ReorderLevels.Of(levels, pid),
                        use.TryGetValue(pid, out var u) ? u : 0, c.SoldByLength);
                    var qty = c.SoldByLength ? suggest / 100m : suggest;
                    draft.Add(new DraftLine(pid, qty > 0 ? qty.ToString("0.##") : "",
                        c.SoldByLength ? UnitOfMeasure.Meter : "", c.UnitCost?.ToString("0.00") ?? ""));
                }
            }

            ViewData["Choices"] = choices;
            ViewData["Draft"] = draft;
            ViewData["Suppliers"] = await ActiveSuppliers();
            return View(new Delivery { SupplierID = supplierId, DeliveryDate = PhTime.Now.Date });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            int? supplierId, string? referenceNo, DateTime? deliveryDate, string? notes,
            int[]? productId, string[]? quantity, string[]? unit, string[]? unitCost)
        {
            if (!await _ledger.Available())
                return View("~/Views/Supplier/NeedsScript.cshtml");

            productId ??= Array.Empty<int>();
            string At(string[]? a, int i) => a != null && i < a.Length ? (a[i] ?? "").Trim() : "";

            var choices = await Choices();
            var errors = new List<string>();
            var lines = new List<(ProductChoice Product, decimal Qty, string? Unit, decimal? Cost)>();
            var draft = new List<DraftLine>();

            for (var i = 0; i < productId.Length; i++)
            {
                var qtyText = At(quantity, i);
                var costText = At(unitCost, i);
                var unitText = At(unit, i);
                if (productId[i] <= 0 && qtyText == "" && costText == "")
                    continue; // an empty row left at the bottom

                draft.Add(new DraftLine(productId[i], qtyText, unitText, costText));
                var product = choices.FirstOrDefault(c => c.ProductID == productId[i]);
                var n = i + 1;
                if (product == null) { errors.Add($"Line {n}: pick a product."); continue; }

                if (!decimal.TryParse(qtyText, System.Globalization.NumberStyles.Number,
                        System.Globalization.CultureInfo.InvariantCulture, out var qty) || qty <= 0)
                {
                    errors.Add($"Line {n} ({product.ProductName}): enter how much came in.");
                    continue;
                }
                if (!product.SoldByLength && qty != decimal.Truncate(qty))
                {
                    errors.Add($"Line {n} ({product.ProductName}): pieces come in whole numbers.");
                    continue;
                }

                decimal? cost = null;
                // Staff take the delivery in; the cost is the owner's to enter.
                if (!AppRoles.CanSeeCosts(User))
                    costText = "";
                if (costText != "")
                {
                    if (!InventoryController.TryMoney(costText, out var c))
                    {
                        errors.Add($"Line {n} ({product.ProductName}): the unit cost should be an amount in pesos.");
                        continue;
                    }
                    cost = c;
                }

                var lineUnit = product.SoldByLength
                    ? (UnitOfMeasure.LengthUnits.Contains(unitText) ? unitText : UnitOfMeasure.Meter)
                    : null;
                lines.Add((product, qty, lineUnit, cost));
            }

            if (lines.Count == 0 && errors.Count == 0)
                errors.Add("Add at least one product to the delivery.");
            if (lines.GroupBy(l => l.Product.ProductID).Any(g => g.Count() > 1))
                errors.Add("A product is listed twice - put it on one line.");

            Supplier? supplier = null;
            if (supplierId != null)
            {
                supplier = await _context.Suppliers.FindAsync(supplierId);
                if (supplier == null) errors.Add("That supplier was not found.");
            }

            var date = (deliveryDate ?? PhTime.Now).Date;
            if (date > PhTime.Now.Date)
                errors.Add("The delivery date can't be in the future.");

            var head = new Delivery
            {
                SupplierID = supplierId,
                ReferenceNo = string.IsNullOrWhiteSpace(referenceNo) ? null : referenceNo.Trim(),
                DeliveryDate = date,
                Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
            };

            if (head.ReferenceNo is { Length: > 60 }) errors.Add("The receipt number is too long (60 characters at most).");
            if (head.Notes is { Length: > 500 }) errors.Add("The notes are too long (500 characters at most).");

            if (errors.Count > 0)
            {
                foreach (var e in errors) ModelState.AddModelError(string.Empty, e);
                ViewData["Choices"] = choices;
                ViewData["Draft"] = draft;
                ViewData["Suppliers"] = await ActiveSuppliers();
                return View(head);
            }

            head.UserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            head.CreatedAt = PhTime.Now;

            await using var tx = await _context.Database.BeginTransactionAsync();
            _context.Deliveries.Add(head);
            await _context.SaveChangesAsync();

            var reference = head.ReferenceNo != null
                ? $"{head.Number} · {head.ReferenceNo}"
                : head.Number;

            foreach (var line in lines)
            {
                await _inventory.StockIn(line.Product.ProductID, line.Qty, head.UserId, line.Unit,
                    new StockTag(StockReasons.Delivery, "Delivery", head.DeliveryID, reference,
                        UnitCost: line.Cost, DeliveryID: head.DeliveryID));
                if (line.Cost != null)
                    await _ledger.SetCost(line.Product.ProductID, line.Cost);
            }
            await tx.CommitAsync();

            TempData["Success"] =
                $"Received {lines.Count} product{(lines.Count == 1 ? "" : "s")}" +
                (supplier != null ? $" from {supplier.SupplierName}" : "") + ". Stock is updated.";
            return RedirectToAction(nameof(Details), new { id = head.DeliveryID });
        }

        private async Task<List<ProductChoice>> Choices()
        {
            var products = await _context.Products.AsNoTracking()
                .Where(p => p.IsActive)
                .Select(p => new { p.ProductID, p.ProductName, p.CategoryID, p.Category.CategoryName })
                .ToListAsync();
            var stock = (await _inventory.GetStockLevels()).ToDictionary(s => s.ProductID, s => s.StockOnHand ?? 0);
            var costs = await _ledger.Costs();

            return products
                .Select(p => new ProductChoice(
                    p.ProductID, p.ProductName, ProductCategories.Canonical(p.CategoryName),
                    UnitOfMeasure.ForProduct(p.ProductID, p.CategoryID, p.CategoryName),
                    costs.TryGetValue(p.ProductID, out var c) ? c : null,
                    stock.TryGetValue(p.ProductID, out var s) ? s : 0))
                .OrderBy(p => p.CategoryName).ThenBy(p => p.ProductName)
                .ToList();
        }

        private async Task<List<Supplier>> ActiveSuppliers() =>
            await _context.Suppliers.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.SupplierName).ToListAsync();
    }
}
