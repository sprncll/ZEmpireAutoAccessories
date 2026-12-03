/* ============================================================================
   A reorder level for each product
   ----------------------------------------------------------------------------
   THIS CHANGES THE SCHEMA: it adds one table, inv.ProductReorderLevel.
   Nothing that already exists is altered.

   Why: "low stock" was 5 for everything - 5 floor mats and 5 cm of film
   alike. A product that sells ten a week needs reordering long before 5; a
   slow one never gets near it. Each product can now say where its own line
   is, set on the Inventory list ("Reorder at"). A product with no level of
   its own keeps the old figure of 5.

   The level is kept in the product's stock unit: pieces, or centimetres for
   film sold by length (the Inventory list takes and shows metres).

   Until this script has been run the app keeps using 5 for everything and
   the Reorder at column says so. It takes effect within two minutes of
   running, without restarting the site.

   Run it once, against each database. Running it again does nothing.
   ========================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

SELECT 'Database: ' + DB_NAME() + ' on ' + @@SERVERNAME AS [Running against];

IF OBJECT_ID(N'inv.ProductReorderLevel', N'U') IS NULL
BEGIN
    CREATE TABLE inv.ProductReorderLevel
    (
        ProductID     INT            NOT NULL
            CONSTRAINT PK_ProductReorderLevel PRIMARY KEY
            CONSTRAINT FK_ProductReorderLevel_Product
                REFERENCES cat.Product (ProductID) ON DELETE CASCADE,
        ReorderLevel  DECIMAL(12, 2) NOT NULL
            CONSTRAINT CK_ProductReorderLevel_Level CHECK (ReorderLevel >= 0)
    );

    PRINT 'Created inv.ProductReorderLevel.';
END
ELSE
    PRINT 'inv.ProductReorderLevel already exists - nothing to do.';
