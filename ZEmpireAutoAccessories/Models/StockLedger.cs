using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZEmpireAutoAccessories.Models
{
    // ===== Created by Database/AddStockLedger.sql =====

    /// <summary>Someone the shop buys stock from.</summary>
    [Table("Supplier", Schema = "inv")]
    public class Supplier
    {
        [Key]
        public int SupplierID { get; set; }

        [Required(ErrorMessage = "Enter the supplier's name."), MaxLength(120)]
        [Display(Name = "Supplier name")]
        public string SupplierName { get; set; } = string.Empty;

        [MaxLength(100), Display(Name = "Contact person")]
        public string? ContactPerson { get; set; }

        [MaxLength(30), Display(Name = "Contact number")]
        public string? ContactNumber { get; set; }

        [MaxLength(120), EmailAddress(ErrorMessage = "That doesn't look like an email address.")]
        public string? Email { get; set; }

        [MaxLength(250)]
        public string? Address { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        [Display(Name = "Active")]
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; }

        public ICollection<Delivery> Deliveries { get; set; } = new List<Delivery>();
    }

    /// <summary>
    /// One supplier receipt taken into stock: many products, one DR or
    /// invoice number. Its lines are the stock-in movements that carry its
    /// DeliveryID on their <see cref="TransactionInfo"/>.
    /// </summary>
    [Table("Delivery", Schema = "inv")]
    public class Delivery
    {
        [Key]
        public int DeliveryID { get; set; }

        public int? SupplierID { get; set; }

        [MaxLength(60)]
        public string? ReferenceNo { get; set; }

        [Column(TypeName = "date")]
        public DateTime DeliveryDate { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public string UserId { get; set; } = null!;
        public DateTime CreatedAt { get; set; }

        public Supplier? Supplier { get; set; }
        public ApplicationUser User { get; set; } = null!;

        public string Number => $"DL-{DeliveryDate:yyyy}-{DeliveryID:D5}";
    }

    /// <summary>
    /// Why one stock movement happened. One row per inv.InventoryTransaction,
    /// kept beside it rather than in it so the ledger table is not altered and
    /// a movement made before the script simply has no row.
    /// </summary>
    [Table("TransactionInfo", Schema = "inv")]
    public class TransactionInfo
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int InventoryTransactionID { get; set; }

        [Required, MaxLength(30)]
        public string Reason { get; set; } = StockReasons.Other;

        /// <summary>"JobOrder", "ServiceInvoice", "Sale", "Count" or "Delivery".</summary>
        [MaxLength(20)]
        public string? DocumentKind { get; set; }

        public int? DocumentID { get; set; }

        /// <summary>The number printed on the document, e.g. "JO-2026-00047".</summary>
        [MaxLength(60)]
        public string? Reference { get; set; }

        [MaxLength(250)]
        public string? Note { get; set; }

        /// <summary>Per piece, or per metre for roll goods, at the time of the movement.</summary>
        [Column(TypeName = "decimal(12,2)")]
        public decimal? UnitCost { get; set; }

        public int? DeliveryID { get; set; }

        public InventoryTransaction Transaction { get; set; } = null!;
        public Delivery? Delivery { get; set; }
    }

    /// <summary>A product's current unit cost: per piece, or per metre for roll goods.</summary>
    [Table("ProductCost", Schema = "inv")]
    public class ProductCost
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int ProductID { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal UnitCost { get; set; }

        public DateTime UpdatedAt { get; set; }
    }

    /// <summary>What a movement is about to be recorded as. See StockLedger.</summary>
    public record StockTag(
        string Reason,
        string? DocumentKind = null,
        int? DocumentID = null,
        string? Reference = null,
        string? Note = null,
        decimal? UnitCost = null,
        int? DeliveryID = null);

    /// <summary>
    /// Why stock moves. Each reason goes one way only, so a list of them
    /// splits into what can be picked for a stock-in and for a stock-out.
    /// </summary>
    public static class StockReasons
    {
        // In
        public const string Delivery = "Delivery";
        public const string CustomerReturn = "CustomerReturn";
        public const string JobReversed = "JobReversed";
        public const string CountGain = "CountGain";
        public const string Opening = "Opening";

        // Out
        public const string UsedOnJob = "UsedOnJob";
        public const string Sold = "Sold";
        public const string Damaged = "Damaged";
        public const string InternalUse = "InternalUse";
        public const string ReturnToSupplier = "ReturnToSupplier";
        public const string CountLoss = "CountLoss";

        // Either way
        public const string Other = "Other";

        /// <summary>A movement made before Database/AddStockLedger.sql was run.</summary>
        public const string NotRecorded = "";

        public sealed record Reason(string Code, string Label, string? Direction, bool Pickable, string Tone);

        public static readonly IReadOnlyList<Reason> All = new Reason[]
        {
            new(Delivery,         "Delivery",            "IN",  true,  "in"),
            new(CustomerReturn,   "Customer return",     "IN",  true,  "in"),
            new(Opening,          "Opening stock",       "IN",  true,  "in"),
            new(JobReversed,      "Job reopened",        "IN",  false, "doc"),
            new(CountGain,        "Count adjustment +",  "IN",  false, "count"),
            new(UsedOnJob,        "Used on job",         "OUT", true,  "doc"),
            new(Sold,             "Counter sale",        "OUT", false, "doc"),
            new(Damaged,          "Damaged / waste",     "OUT", true,  "loss"),
            new(InternalUse,      "Shop use",            "OUT", true,  "out"),
            new(ReturnToSupplier, "Returned to supplier","OUT", true,  "out"),
            new(CountLoss,        "Count adjustment -",  "OUT", false, "count"),
            new(Other,            "Other",               null,  true,  "muted"),
        };

        public static IEnumerable<Reason> PickableFor(string direction) =>
            All.Where(r => r.Pickable && (r.Direction == null || r.Direction == direction));

        public static Reason? Find(string? code) =>
            All.FirstOrDefault(r => string.Equals(r.Code, code, StringComparison.OrdinalIgnoreCase));

        public static string LabelOf(string? code) =>
            string.IsNullOrEmpty(code) ? "Not recorded" : Find(code)?.Label ?? code;

        public static string ToneOf(string? code) =>
            string.IsNullOrEmpty(code) ? "muted" : Find(code)?.Tone ?? "muted";

        /// <summary>Whether this reason can be typed by hand for a stock-in ("IN") or stock-out ("OUT").</summary>
        public static bool CanPick(string? code, string direction) =>
            PickableFor(direction).Any(r => r.Code == code);

        /// <summary>Movements that use stock up, for "how fast does it go".</summary>
        public static readonly IReadOnlySet<string> Consumption =
            new HashSet<string> { UsedOnJob, Sold, InternalUse, Damaged };
    }

    /// <summary>One line of the Stock Movements screen and the product history.</summary>
    public class StockMovementRow
    {
        public int TransactionID { get; set; }
        public DateTime Date { get; set; }
        public int ProductID { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public bool SoldByLength { get; set; }
        public bool IsIn { get; set; }

        /// <summary>In the stock unit (pieces or cm).</summary>
        public decimal Quantity { get; set; }

        public string? Reason { get; set; }
        public string? DocumentKind { get; set; }
        public int? DocumentID { get; set; }
        public string? Reference { get; set; }
        public string? Note { get; set; }
        public decimal? UnitCost { get; set; }
        public int? DeliveryID { get; set; }
        public string? SupplierName { get; set; }
        public string User { get; set; } = string.Empty;

        /// <summary>Stock after this movement - filled on the product history only.</summary>
        public decimal? Balance { get; set; }

        /// <summary>Pieces, or metres for roll goods - the unit cost is per this.</summary>
        public decimal CostQuantity => SoldByLength ? Quantity / 100m : Quantity;

        public decimal? Value => UnitCost * CostQuantity;
        public decimal Signed => IsIn ? Quantity : -Quantity;
    }

    /// <summary>A product's pace and what to order, from the last few weeks of use.</summary>
    public class ReorderSuggestion
    {
        public int ProductID { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public bool SoldByLength { get; set; }
        public decimal StockOnHand { get; set; }
        public decimal ReorderLevel { get; set; }

        /// <summary>Used per day, in the stock unit, over the usage window.</summary>
        public decimal DailyUse { get; set; }

        /// <summary>Null when nothing was used in the window.</summary>
        public decimal? DaysLeft { get; set; }

        /// <summary>In the stock unit; 0 means nothing to order.</summary>
        public decimal SuggestedOrder { get; set; }

        public decimal? UnitCost { get; set; }
        public int? LastSupplierID { get; set; }
        public string? LastSupplierName { get; set; }
        public DateTime? LastDelivered { get; set; }

        public decimal OrderCostQuantity => SoldByLength ? SuggestedOrder / 100m : SuggestedOrder;
        public decimal? OrderValue => UnitCost * OrderCostQuantity;
    }
}
