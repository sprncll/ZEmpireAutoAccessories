using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Services
{
    /// <summary>
    /// Each product's reorder level - the one place "low stock" is decided.
    /// The Inventory list, the dashboard, Reports and stock counts all ask
    /// here, so a level set once is the level everywhere.
    ///
    /// Until Database/AddReorderLevels.sql has been run there are no levels
    /// to read and every product uses <see cref="Default"/>, as before.
    /// </summary>
    public class ReorderLevels
    {
        /// <summary>The level a product without its own is held to - the old fixed figure.</summary>
        public const decimal Default = 5m;

        private readonly ApplicationDbContext _context;
        private readonly SchemaStatus _schema;

        public ReorderLevels(ApplicationDbContext context, SchemaStatus schema)
        {
            _context = context;
            _schema = schema;
        }

        /// <summary>Whether levels can be set yet - the table is there.</summary>
        public Task<bool> Available() => _schema.Has(_context, SchemaStatus.ReorderLevels);

        /// <summary>The products that have a level of their own, by ProductID.</summary>
        public async Task<Dictionary<int, decimal>> All()
        {
            if (!await Available())
                return new Dictionary<int, decimal>();

            return await _context.ProductReorderLevels
                .AsNoTracking()
                .ToDictionaryAsync(r => r.ProductID, r => r.ReorderLevel);
        }

        public static decimal Of(IReadOnlyDictionary<int, decimal> levels, int productId) =>
            levels.TryGetValue(productId, out var level) ? level : Default;

        /// <summary>At or below its level, with something still on the shelf.</summary>
        public static bool IsLow(decimal stock, decimal level) => stock > 0 && stock <= level;

        /// <summary>
        /// Sets a product's level, in its stock unit. Null puts it back on the
        /// default. Returns false when the table is not there yet.
        /// </summary>
        public async Task<bool> Set(int productId, decimal? level)
        {
            if (!await Available())
                return false;

            var row = await _context.ProductReorderLevels.FindAsync(productId);
            if (level == null)
            {
                if (row != null)
                    _context.ProductReorderLevels.Remove(row);
            }
            else if (row == null)
            {
                _context.ProductReorderLevels.Add(new ProductReorderLevel { ProductID = productId, ReorderLevel = level.Value });
            }
            else
            {
                row.ReorderLevel = level.Value;
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
