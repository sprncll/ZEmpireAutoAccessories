using Microsoft.EntityFrameworkCore;
using ZEmpireAutoAccessories.Data;
using ZEmpireAutoAccessories.Models;
using ZEmpireAutoAccessories.Services;

namespace ZEmpireAutoAccessories.Tests;

/// <summary>A fresh in-memory database per test, with a few products in it.</summary>
public static class TestDb
{
    public const string User = "test-user";
    public const int Mats = 1;      // pieces
    public const int Visor = 2;     // pieces
    public const int Tint = 3;      // roll goods, held in cm

    public static ApplicationDbContext Create()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        var db = new ApplicationDbContext(options);

        db.ProductCategories.AddRange(
            new ProductCategory { CategoryID = 1, CategoryName = "Accessories" },
            new ProductCategory { CategoryID = 2, CategoryName = "Window Tint" });
        db.Products.AddRange(
            new Product { ProductID = Mats, CategoryID = 1, ProductName = "Floor Mat", IsActive = true },
            new Product { ProductID = Visor, CategoryID = 1, ProductName = "Rain Visor", IsActive = true },
            new Product { ProductID = Tint, CategoryID = 2, ProductName = "Carbon Tint", IsActive = true });
        db.SaveChanges();
        return db;
    }

    public static (InventoryService Inventory, StockLedger Ledger) Services(ApplicationDbContext db)
    {
        var ledger = new StockLedger(db, new SchemaStatus());
        return (new InventoryService(db, ledger), ledger);
    }
}
