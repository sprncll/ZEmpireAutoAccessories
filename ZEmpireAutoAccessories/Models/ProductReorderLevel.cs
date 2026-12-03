using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZEmpireAutoAccessories.Models
{
    /// <summary>
    /// Where a product counts as running low: at or below this much on hand,
    /// in its stock unit (pieces, or centimetres for film sold by length).
    /// A product with no row uses <see cref="Services.ReorderLevels.Default"/>.
    /// Created by Database/AddReorderLevels.sql.
    /// </summary>
    [Table("ProductReorderLevel", Schema = "inv")]
    public class ProductReorderLevel
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.None)]
        public int ProductID { get; set; }

        [Column(TypeName = "decimal(12,2)")]
        public decimal ReorderLevel { get; set; }
    }
}
