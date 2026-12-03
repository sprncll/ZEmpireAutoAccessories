using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services.Interfaces;

namespace ZEmpireAutoAccessories.Services
{
    public class ReportService : IReportService
    {
        private readonly ApplicationDbContext _context;
        private readonly SchemaStatus _schema;

        public ReportService(ApplicationDbContext context, SchemaStatus schema)
        {
            _context = context;
            _schema = schema;
        }

        public Task<CollectedTotal> GetDailySales() =>
            Collected(PhTime.Today, PhTime.Today.AddDays(1));

        public Task<CollectedTotal> GetWeeklySales()
        {
            var startOfWeek = PhTime.Today.AddDays(-(int)PhTime.Today.DayOfWeek);
            return Collected(startOfWeek, startOfWeek.AddDays(7));
        }

        public Task<CollectedTotal> GetMonthlySales()
        {
            var startOfMonth = new DateTime(PhTime.Today.Year, PhTime.Today.Month, 1);
            return Collected(startOfMonth, startOfMonth.AddMonths(1));
        }

        /// <summary>
        /// What was taken between two instants: product sales plus the service
        /// invoices actually paid.
        ///
        /// These figures used to count sales.Sales alone, which left every
        /// service invoice off the front page of the reports - in a shop whose
        /// work is mostly service, the headline number was a fraction of the
        /// takings and a P42,000 tint job did not move it at all.
        ///
        /// A service invoice counts only once it is Paid, which is the rule
        /// Cashiering and the Collections report use, so the three agree.
        ///
        /// It is dated by InvoiceDate, not by when the money came in, because
        /// there is nowhere to record the latter - sales.ServiceInvoice has no
        /// paid-at column and adding one is off the table. So an invoice
        /// raised yesterday and paid today lands on yesterday, and yesterday's
        /// figure moves when it is paid. Cashiering ranges the same way, which
        /// is what keeps the two agreeing; the alternative would be a headline
        /// figure that disagrees with the screen it links to.
        /// </summary>
        private async Task<CollectedTotal> Collected(DateTime from, DateTime toExclusive)
        {
            return new CollectedTotal
            {
                Sales = await _context.Sales
                    .Where(s => s.SalesDate >= from && s.SalesDate < toExclusive)
                    .SumAsync(s => (decimal?)s.TotalAmount) ?? 0,

                // Every payment taken in the period, on the day it was taken,
                // less anything given back - once the ledger is there. Until
                // then, invoices that reached Paid, by the day they were
                // raised, as before.
                ServiceInvoices = await _schema.Has(_context, SchemaStatus.Payments)
                    ? await _context.ServiceInvoicePayments
                        .Where(p => p.PaymentDate >= from && p.PaymentDate < toExclusive)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0
                    : await _context.ServiceInvoices
                        .Where(i => i.InvoiceDate >= from && i.InvoiceDate < toExclusive
                                    && i.Status == "Paid")
                        .SumAsync(i => (decimal?)i.TotalAmount) ?? 0
            };
        }

        public async Task<List<VwStockOnHand>> GetLowStock()
        {
            // Each product against its own level, so the line is drawn in
            // memory: the catalogue is small, and the view knows nothing of
            // reorder levels.
            var levels = await new ReorderLevels(_context, _schema).All();
            var stock = await _context.StockOnHand.AsNoTracking().ToListAsync();

            return stock
                .Where(s => (s.StockOnHand ?? 0) <= ReorderLevels.Of(levels, s.ProductID))
                .OrderBy(s => s.StockOnHand)
                .ToList();
        }

        public async Task<List<Sale>> GetRecentSales(int count = 10)
        {
            return await _context.Sales
                .Include(s => s.Customer)
                .OrderByDescending(s => s.SalesDate)
                .Take(count)
                .ToListAsync();
        }
    }
}
