using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using ZEmpireAutoAccessories.Authorization;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;
using ZEmpireAutoAccessories.Services.Interfaces;

namespace ZEmpireAutoAccessories.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly IReportService _reportService;
        private readonly ExpiryService _expiry;
        private readonly SchemaStatus _schema;
        private readonly ActivityFeed _feed;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, IReportService reportService, ExpiryService expiry, SchemaStatus schema, ActivityFeed feed)
        {
            _schema = schema;
            _feed = feed;
            _logger = logger;
            _context = context;
            _reportService = reportService;
            _expiry = expiry;
        }

        public async Task<IActionResult> Index()
        {
            var modules = new HashSet<string>(
                User.FindAll(AppClaims.ModuleAccess).Select(c => c.Value),
                StringComparer.OrdinalIgnoreCase);

            // Each quick-stat only appears if the user actually has access to
            // the module it links to.
            var stats = new List<DashboardStat>();

            // So Active Warranties does not count covers that ended last
            // month. A failure here costs nothing but a stale figure.
            try { await _expiry.Sweep(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Expiry sweep failed on the dashboard"); }

            // The dashboard is where everyone lands after signing in, so one
            // figure that cannot be read - a reporting view missing from this
            // database, say - must not turn the whole screen into an error
            // page. Each tile is fetched on its own; one that fails is left
            // out, logged, and named on the screen, and the rest still show.
            var failures = new List<(string Tile, string Reason)>();

            async Task Tile(string name, Func<Task> load)
            {
                try
                {
                    await load();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Dashboard tile {Tile} could not be loaded", name);
                    failures.Add((name, ex.GetBaseException().Message));
                }
            }

            // Peso figures are Admin-only - Staff still gets the operational
            // counts below (job orders, stock, warranties), just not revenue.
            // Everything taken today, not product sales alone - most of this
            // shop's money comes in on service invoices, which this figure
            // used to leave out entirely.
            //
            // Which half is shown follows what the user holds, the same way
            // Cashiering narrows its rows. A Sales-only user seeing a figure
            // with invoice money in it, on a tile linking to a screen that
            // then hides those rows, is a number they cannot reconcile.
            var seesSales = modules.Contains("Sales");
            var seesInvoices = modules.Contains("Service Invoices");

            if ((seesSales || seesInvoices) && User.IsInRole("Admin"))
            await Tile("Collected Today", async () =>
            {
                var today = await _reportService.GetDailySales();

                var amount = seesSales && seesInvoices ? today.Total
                    : seesSales ? today.Sales
                    : today.ServiceInvoices;

                var label = seesSales && seesInvoices ? "Collected Today"
                    : seesSales ? "Today's Sales"
                    : "Today's Service Invoices";

                stats.Add(new DashboardStat(label, "₱" + amount.ToString("N2"),
                    Url.Action("Index", "Cashiering")!, "sales", StatTone.Plain,
                    PhTime.Today.ToString("MMM d")));
            });

            // Money still owed on service invoices: unpaid ones and the rest
            // of a part-paid one. The peso figure is Admin's; everyone with
            // the module sees how many.
            if (seesInvoices)
            await Tile("Unpaid Balances", async () =>
            {
                var owed = await _context.ServiceInvoices
                    .Where(i => i.Status == "Pending")
                    .Select(i => new { Left = i.TotalAmount - i.AmountPaid })
                    .ToListAsync();
                var count = owed.Count(o => o.Left > 0);
                var amount = owed.Where(o => o.Left > 0).Sum(o => o.Left);
                var note = count == 0 ? "All paid up" : $"{count} invoice{(count == 1 ? "" : "s")} to collect";
                stats.Add(new DashboardStat(
                    "Unpaid Balances",
                    User.IsInRole("Admin") ? "₱" + amount.ToString("N2") : count.ToString(),
                    Url.Action("Index", "ServiceInvoice", new { status = "Pending" })!, "owed",
                    count > 0 ? StatTone.Waiting : StatTone.Plain, note));
            });

            // Every car the shop has taken in and not finished: waiting to
            // start, or being worked on. Opens the job order board.
            if (modules.Contains("Job Orders"))
            await Tile("Cars in the Shop", async () =>
            {
                var open = await _context.JobOrders
                    .Where(j => j.Status == "Pending" || j.Status == "In Progress")
                    .GroupBy(j => j.Status)
                    .Select(g => new { g.Key, Count = g.Count() })
                    .ToListAsync();
                var waiting = open.FirstOrDefault(o => o.Key == "Pending")?.Count ?? 0;
                var working = open.FirstOrDefault(o => o.Key == "In Progress")?.Count ?? 0;
                stats.Add(new DashboardStat(
                    "Cars in the Shop", (waiting + working).ToString(),
                    Url.Action("Board", "JobOrder")!, "car",
                    waiting > 0 ? StatTone.Waiting : StatTone.Plain,
                    waiting + working == 0 ? "None right now" : $"{waiting} waiting · {working} being worked on"));
            });

            if (modules.Contains("Inventory"))
            await Tile("Low Stock Items", async () =>
            {
                var lowStock = (await _reportService.GetLowStock()).Count;

                // The one figure on this screen that means somebody has to act
                // before a job is turned away. It gets the loud treatment.
                stats.Add(new DashboardStat(
                    "Low Stock Items", lowStock.ToString(),
                    Url.Action("Index", "Inventory", new { status = "LowStock" })!, "stock",
                    lowStock > 0 ? StatTone.Attention : StatTone.Plain,
                    lowStock == 0 ? "All stocked" : "Running out"));
            });

            if (modules.Contains("Warranty"))
            await Tile("Active Warranties", async () =>
            {
                var active = await _context.Warranties.CountAsync(w => w.WarrantyStatus == "Active");
                stats.Add(new DashboardStat(
                    "Active Warranties", active.ToString(),
                    Url.Action("Index", "Warranty", new { status = "Active" })!, "warranty",
                    StatTone.Plain, "Currently covered"));
            });

            ViewData["Stats"] = stats;

            // The last few things anyone did, for an Admin: who changed what,
            // at a glance, with the full log one click away. Only once the
            // log's table exists; a failure costs the panel, never the page.
            if (User.IsInRole("Admin"))
            {
                try
                {
                    if (await _schema.Has(_context, SchemaStatus.ActivityLog))
                        // Grouped and worded for an owner - see ActivityFeed.
                        ViewData["RecentActivity"] = await _feed.Recent(5,
                            (controller, id) => Url.Action("Details", controller, new { id }));
                    else
                        ViewData["ActivityNotInstalled"] = true;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Recent activity could not be read for the dashboard");
                }
            }
            ViewData["StatFailures"] = failures;
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            // What failed and where. UseExceptionHandler has already written
            // the full exception to the log; this is so somebody standing at
            // the counter can say more than "it broke".
            var failure = HttpContext.Features.Get<IExceptionHandlerPathFeature>();

            var model = new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier,
                Path = failure?.Path,
            };

            // The reason itself goes to Admin only. It can name tables and
            // columns, which is exactly what the owner needs to fix a missing
            // script and nothing a cashier needs to see.
            if (failure?.Error is { } error && User.IsInRole("Admin"))
            {
                var root = error.GetBaseException();
                model.ErrorType = root.GetType().Name;
                model.ErrorMessage = root.Message;
            }

            return View(model);
        }
    }
}
