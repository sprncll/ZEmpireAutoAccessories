using ZEmpireAutoAccessories.Models;

namespace ZEmpireAutoAccessories.Services.Interfaces
{
    public interface IReportService
    {
        Task<CollectedTotal> GetDailySales();

        Task<CollectedTotal> GetWeeklySales();

        Task<CollectedTotal> GetMonthlySales();

        /// <summary>Products at or below their own reorder level (see ReorderLevels), out of stock included.</summary>
        Task<List<VwStockOnHand>> GetLowStock();

        Task<List<Sale>> GetRecentSales(int count = 10);
    }
}
