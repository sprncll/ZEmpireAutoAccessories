namespace ZEmpireAutoAccessories.Models
{
    /// <summary>What one payment does to an invoice.</summary>
    /// <param name="Tendered">What was handed over, after a card or transfer is capped at the balance.</param>
    /// <param name="Applied">How much of it goes to the invoice.</param>
    /// <param name="PaidAfter">The invoice's AmountPaid afterwards.</param>
    /// <param name="Change">The invoice's ChangeAmount afterwards: only ever the overpayment.</param>
    /// <param name="Note">"Down payment", "Balance" or "Full payment".</param>
    public record InvoicePaymentResult(decimal Tendered, decimal Applied, decimal PaidAfter, decimal Change, string Note)
    {
        public bool Settled(decimal total) => PaidAfter >= total;
    }

    public static class InvoicePayment
    {
        /// <summary>
        /// The arithmetic of taking a payment on an invoice, kept apart from
        /// the screen so it can be tested on its own.
        ///
        /// A mode that settles exactly (a transfer, a wallet, a card) is
        /// charged what is owed and gives nothing back, so anything at or
        /// above the balance becomes the balance. Below it, any mode is a
        /// deposit. Change exists only once the whole total is covered -
        /// below it there is a balance owed, not change - which is what
        /// CK_ServiceInvoice_Math requires of the row.
        /// </summary>
        public static InvoicePaymentResult Apply(decimal total, decimal alreadyPaid, decimal tendered, bool settlesExactly)
        {
            var balance = total - alreadyPaid;
            if (tendered >= balance && settlesExactly)
                tendered = balance;

            var applied = Math.Min(tendered, balance);
            var paidAfter = alreadyPaid + tendered;
            var change = paidAfter > total ? paidAfter - total : 0m;
            var note = paidAfter < total ? "Down payment"
                     : alreadyPaid > 0m ? "Balance"
                     : "Full payment";

            return new InvoicePaymentResult(tendered, applied, paidAfter, change, note);
        }

        /// <summary>The change an invoice carries for what has been paid against its total.</summary>
        public static decimal ChangeFor(decimal total, decimal paid) => paid > total ? paid - total : 0m;
    }
}
