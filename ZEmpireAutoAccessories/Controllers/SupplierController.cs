using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Authorization;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Controllers
{
    /// <summary>
    /// Who the shop buys from. Part of Inventory, like stock counts, rather
    /// than a module of its own. Needs Database/AddStockLedger.sql.
    /// </summary>
    [ModuleAuthorize("Inventory")]
    public class SupplierController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly StockLedger _ledger;

        public SupplierController(ApplicationDbContext context, StockLedger ledger)
        {
            _context = context;
            _ledger = ledger;
        }

        public class SupplierRow
        {
            public Supplier Supplier { get; set; } = null!;
            public int Deliveries { get; set; }
            public DateTime? LastDelivery { get; set; }
            public decimal Bought { get; set; }
        }

        public async Task<IActionResult> Index(string? q, bool inactive = false)
        {
            if (!await _ledger.Available())
                return View("NeedsScript");

            var query = _context.Suppliers.AsNoTracking().Where(s => inactive || s.IsActive);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = q.Trim();
                query = query.Where(s => s.SupplierName.Contains(term)
                                         || (s.ContactPerson != null && s.ContactPerson.Contains(term))
                                         || (s.ContactNumber != null && s.ContactNumber.Contains(term)));
            }

            var suppliers = await query.OrderBy(s => s.SupplierName).ToListAsync();
            var ids = suppliers.Select(s => s.SupplierID).ToList();

            var deliveries = await _context.Deliveries.AsNoTracking()
                .Where(d => d.SupplierID != null && ids.Contains(d.SupplierID.Value))
                .GroupBy(d => d.SupplierID!.Value)
                .Select(g => new { g.Key, Count = g.Count(), Last = g.Max(d => d.DeliveryDate) })
                .ToDictionaryAsync(x => x.Key);

            var bought = await BoughtBySupplier(ids);

            ViewData["Search"] = q;
            ViewData["Inactive"] = inactive;
            ViewData["InactiveCount"] = await _context.Suppliers.CountAsync(s => !s.IsActive);

            return View(suppliers.Select(s => new SupplierRow
            {
                Supplier = s,
                Deliveries = deliveries.TryGetValue(s.SupplierID, out var d) ? d.Count : 0,
                LastDelivery = deliveries.TryGetValue(s.SupplierID, out var d2) ? d2.Last : null,
                Bought = bought.TryGetValue(s.SupplierID, out var b) ? b : 0
            }).ToList());
        }

        /// <summary>What has been received from each supplier, at the cost on each line.</summary>
        private async Task<Dictionary<int, decimal>> BoughtBySupplier(List<int> ids)
        {
            var lines = await _context.TransactionInfos.AsNoTracking()
                .Where(i => i.DeliveryID != null && i.UnitCost != null
                            && i.Delivery!.SupplierID != null && ids.Contains(i.Delivery.SupplierID.Value))
                .Select(i => new
                {
                    SupplierID = i.Delivery!.SupplierID!.Value,
                    i.Transaction.ProductID,
                    i.Transaction.Quantity,
                    UnitCost = i.UnitCost!.Value
                })
                .ToListAsync();

            var roll = await RollGoods(lines.Select(l => l.ProductID));
            return lines
                .GroupBy(l => l.SupplierID)
                .ToDictionary(g => g.Key, g => g.Sum(l =>
                    (roll.Contains(l.ProductID) ? l.Quantity / 100m : l.Quantity) * l.UnitCost));
        }

        private async Task<HashSet<int>> RollGoods(IEnumerable<int> productIds)
        {
            var ids = productIds.Distinct().ToList();
            var products = await _context.Products.AsNoTracking()
                .Where(p => ids.Contains(p.ProductID))
                .Select(p => new { p.ProductID, p.CategoryID, p.Category.CategoryName })
                .ToListAsync();
            return products.Where(p => UnitOfMeasure.ForProduct(p.ProductID, p.CategoryID, p.CategoryName))
                .Select(p => p.ProductID).ToHashSet();
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (!await _ledger.Available())
                return View("NeedsScript");
            if (id == null)
                return NotFound();

            var supplier = await _context.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.SupplierID == id);
            if (supplier == null)
                return NotFound();

            ViewData["Deliveries"] = await DeliveryController.Summaries(
                _context, _context.Deliveries.Where(d => d.SupplierID == id), RollGoods);

            // What comes from here, and what it cost last time.
            var lines = await _context.TransactionInfos.AsNoTracking()
                .Where(i => i.Delivery != null && i.Delivery.SupplierID == id)
                .Select(i => new
                {
                    i.Transaction.ProductID,
                    i.Transaction.Product.ProductName,
                    i.Transaction.Quantity,
                    i.UnitCost,
                    i.Delivery!.DeliveryDate,
                    i.InventoryTransactionID
                })
                .ToListAsync();
            var roll = await RollGoods(lines.Select(l => l.ProductID));

            ViewData["Products"] = lines
                .GroupBy(l => new { l.ProductID, l.ProductName })
                .Select(g =>
                {
                    var last = g.OrderByDescending(l => l.DeliveryDate).ThenByDescending(l => l.InventoryTransactionID).First();
                    var isRoll = roll.Contains(g.Key.ProductID);
                    return new SupplierProduct(
                        g.Key.ProductID, g.Key.ProductName, isRoll,
                        g.Sum(l => l.Quantity), last.UnitCost, last.DeliveryDate);
                })
                .OrderBy(p => p.ProductName)
                .ToList();

            return View(supplier);
        }

        public sealed record SupplierProduct(
            int ProductID, string ProductName, bool SoldByLength, decimal Received, decimal? LastCost, DateTime LastDate);

        public async Task<IActionResult> Create()
        {
            if (!await _ledger.Available())
                return View("NeedsScript");
            return View("Edit", new Supplier());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("SupplierName,ContactPerson,ContactNumber,Email,Address,Notes")] Supplier supplier)
        {
            if (!await _ledger.Available())
                return View("NeedsScript");

            Tidy(supplier);
            await CheckName(supplier);
            if (!ModelState.IsValid)
                return View("Edit", supplier);

            supplier.IsActive = true;
            supplier.CreatedAt = PhTime.Now;
            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Added {supplier.SupplierName}.";

            return RedirectToAction(nameof(Details), new { id = supplier.SupplierID });
        }

        // POST: Supplier/QuickCreate - from the delivery screen, without
        // leaving it and losing the lines already typed.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickCreate(string? supplierName, string? contactNumber)
        {
            if (!await _ledger.Available())
                return BadRequest(new { error = "Run Database/AddStockLedger.sql first." });

            var supplier = new Supplier { SupplierName = supplierName ?? "", ContactNumber = contactNumber };
            Tidy(supplier);
            if (supplier.SupplierName.Length == 0)
                return BadRequest(new { error = "Enter the supplier's name." });
            if (supplier.SupplierName.Length > 120 || supplier.ContactNumber is { Length: > 30 })
                return BadRequest(new { error = "That is too long." });

            var existing = await _context.Suppliers.FirstOrDefaultAsync(s => s.SupplierName == supplier.SupplierName);
            if (existing != null)
                return Json(new { id = existing.SupplierID, name = existing.SupplierName, existed = true });

            supplier.IsActive = true;
            supplier.CreatedAt = PhTime.Now;
            _context.Suppliers.Add(supplier);
            await _context.SaveChangesAsync();
            return Json(new { id = supplier.SupplierID, name = supplier.SupplierName, existed = false });
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (!await _ledger.Available())
                return View("NeedsScript");
            var supplier = id == null ? null : await _context.Suppliers.FindAsync(id);
            return supplier == null ? NotFound() : View(supplier);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id,
            [Bind("SupplierID,SupplierName,ContactPerson,ContactNumber,Email,Address,Notes,IsActive")] Supplier input)
        {
            if (!await _ledger.Available())
                return View("NeedsScript");

            var supplier = await _context.Suppliers.FindAsync(id);
            if (supplier == null)
                return NotFound();

            input.SupplierID = id;
            Tidy(input);
            await CheckName(input);
            if (!ModelState.IsValid)
                return View(input);

            supplier.SupplierName = input.SupplierName;
            supplier.ContactPerson = input.ContactPerson;
            supplier.ContactNumber = input.ContactNumber;
            supplier.Email = input.Email;
            supplier.Address = input.Address;
            supplier.Notes = input.Notes;
            supplier.IsActive = input.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Saved {supplier.SupplierName}.";
            return RedirectToAction(nameof(Details), new { id });
        }

        private static void Tidy(Supplier s)
        {
            s.SupplierName = (s.SupplierName ?? "").Trim();
            s.ContactPerson = Blank(s.ContactPerson);
            s.ContactNumber = Blank(s.ContactNumber);
            s.Email = Blank(s.Email);
            s.Address = Blank(s.Address);
            s.Notes = Blank(s.Notes);
        }

        private static string? Blank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

        private async Task CheckName(Supplier s)
        {
            if (string.IsNullOrEmpty(s.SupplierName))
                return;
            if (await _context.Suppliers.AnyAsync(x => x.SupplierName == s.SupplierName && x.SupplierID != s.SupplierID))
                ModelState.AddModelError(nameof(Supplier.SupplierName), $"There is already a supplier called {s.SupplierName}.");
        }
    }
}
