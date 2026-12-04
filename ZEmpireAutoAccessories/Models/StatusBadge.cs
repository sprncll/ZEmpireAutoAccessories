namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// How a status is shown, where the stored word is not what the shop
    /// means by it. Colours themselves are in wwwroot/css/ui.css, one
    /// meaning each: green done or paid, amber waiting, blue being worked
    /// on, red unpaid or cancelled, grey ended.
    /// </summary>
    public static class StatusBadge
    {
        /// <summary>
        /// An invoice is stored Pending until it is paid in full, but nobody
        /// at the counter calls money owed "pending": it is unpaid, or part
        /// paid once a down payment is in.
        /// </summary>
        public static (string Css, string Text) Invoice(string status, decimal amountPaid, decimal total) =>
            status == "Pending"
                ? amountPaid > 0m && amountPaid < total ? ("badge-partial", "Part paid") : ("badge-unpaid", "Unpaid")
                : ("badge-" + status.ToLowerInvariant().Replace(" ", ""), status);
    }
}
