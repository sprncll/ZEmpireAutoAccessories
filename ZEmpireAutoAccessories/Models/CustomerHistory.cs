namespace ZEmpireAutoAccessories.Models
{
    /// <summary>One row of a customer's history: a document, when, what state, how much.</summary>
    public sealed record HistoryRow(int Id, string Number, DateTime Date, string Status, decimal? Amount, string? Note);

    /// <summary>
    /// Everything a customer has had done, for their page: the documents of
    /// each kind, newest first and a screenful of each, with how many there
    /// are in all - and the figures that matter at the counter.
    /// </summary>
    public sealed class CustomerHistory
    {
        public const int Shown = 25;

        public List<HistoryRow>? JobOrders { get; set; }
        public int JobOrderCount { get; set; }
        public int OpenJobOrders { get; set; }

        public List<HistoryRow>? Quotations { get; set; }
        public int QuotationCount { get; set; }

        public List<HistoryRow>? Invoices { get; set; }
        public int InvoiceCount { get; set; }

        /// <summary>What Pending invoices still have owing.</summary>
        public decimal? BalanceDue { get; set; }

        public List<HistoryRow>? Sales { get; set; }
        public int SaleCount { get; set; }

        public List<HistoryRow>? Warranties { get; set; }
        public int WarrantyCount { get; set; }
        public int ActiveWarranties { get; set; }

        /// <summary>Paid invoices plus counter sales. Admin only - null otherwise.</summary>
        public decimal? TotalSpent { get; set; }
    }
}
