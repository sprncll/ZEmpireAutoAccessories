/* ============================================================================
   Stock ledger: reasons, costs, suppliers and deliveries
   ----------------------------------------------------------------------------
   THIS CHANGES THE SCHEMA: it adds four tables. Nothing that already exists
   is altered, and no row already in inv.InventoryTransaction is touched.

     inv.Supplier          who the shop buys from
     inv.Delivery          one supplier receipt (DR / invoice number), many lines
     inv.TransactionInfo   why each stock movement happened: the reason, the
                           job order / invoice / sale / count / delivery behind
                           it, a note, and what one unit cost at the time
     inv.ProductCost       each product's current unit cost, for stock value

   Why: a movement used to say only IN or OUT. Nobody could tell a delivery
   from a job reopened, or a sale from a broken piece thrown away. Every
   movement now says why and links back to where it came from.

   Unit cost is per PIECE, or per METRE for film sold by length.

   Until this script has been run the app works as before: Inventory still
   moves stock, and the new screens say this script is needed. Movements made
   before it was run show as "Not recorded". It takes effect within two
   minutes of running, without restarting the site.

   Run it once, against each database. Running it again does nothing.
   ========================================================================== */

SET NOCOUNT ON;
SET XACT_ABORT ON;

SELECT 'Database: ' + DB_NAME() + ' on ' + @@SERVERNAME AS [Running against];

BEGIN TRANSACTION;

IF OBJECT_ID(N'inv.Supplier', N'U') IS NULL
BEGIN
    CREATE TABLE inv.Supplier
    (
        SupplierID     INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Supplier PRIMARY KEY,
        SupplierName   NVARCHAR(120) NOT NULL CONSTRAINT UQ_Supplier_Name UNIQUE,
        ContactPerson  NVARCHAR(100) NULL,
        ContactNumber  NVARCHAR(30)  NULL,
        Email          NVARCHAR(120) NULL,
        Address        NVARCHAR(250) NULL,
        Notes          NVARCHAR(500) NULL,
        IsActive       BIT NOT NULL CONSTRAINT DF_Supplier_IsActive DEFAULT (1),
        CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_Supplier_CreatedAt DEFAULT (SYSDATETIME())
    );
    PRINT 'Created inv.Supplier.';
END
ELSE PRINT 'inv.Supplier already exists.';

IF OBJECT_ID(N'inv.Delivery', N'U') IS NULL
BEGIN
    CREATE TABLE inv.Delivery
    (
        DeliveryID     INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_Delivery PRIMARY KEY,
        SupplierID     INT NULL
            CONSTRAINT FK_Delivery_Supplier REFERENCES inv.Supplier (SupplierID),
        ReferenceNo    NVARCHAR(60)  NULL,
        DeliveryDate   DATE NOT NULL,
        Notes          NVARCHAR(500) NULL,
        UserId         NVARCHAR(450) NOT NULL
            CONSTRAINT FK_Delivery_User REFERENCES asp.AspNetUsers (Id),
        CreatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_Delivery_CreatedAt DEFAULT (SYSDATETIME())
    );
    CREATE INDEX IX_Delivery_Supplier ON inv.Delivery (SupplierID, DeliveryDate);
    PRINT 'Created inv.Delivery.';
END
ELSE PRINT 'inv.Delivery already exists.';

IF OBJECT_ID(N'inv.TransactionInfo', N'U') IS NULL
BEGIN
    CREATE TABLE inv.TransactionInfo
    (
        InventoryTransactionID INT NOT NULL
            CONSTRAINT PK_TransactionInfo PRIMARY KEY
            CONSTRAINT FK_TransactionInfo_Transaction
                REFERENCES inv.InventoryTransaction (InventoryTransactionID) ON DELETE CASCADE,
        Reason         VARCHAR(30)   NOT NULL,
        DocumentKind   VARCHAR(20)   NULL,
        DocumentID     INT           NULL,
        Reference      NVARCHAR(60)  NULL,
        Note           NVARCHAR(250) NULL,
        UnitCost       DECIMAL(12, 2) NULL
            CONSTRAINT CK_TransactionInfo_UnitCost CHECK (UnitCost IS NULL OR UnitCost >= 0),
        DeliveryID     INT NULL
            CONSTRAINT FK_TransactionInfo_Delivery REFERENCES inv.Delivery (DeliveryID)
    );
    CREATE INDEX IX_TransactionInfo_Delivery ON inv.TransactionInfo (DeliveryID) WHERE DeliveryID IS NOT NULL;
    CREATE INDEX IX_TransactionInfo_Document ON inv.TransactionInfo (DocumentKind, DocumentID) WHERE DocumentID IS NOT NULL;
    PRINT 'Created inv.TransactionInfo.';
END
ELSE PRINT 'inv.TransactionInfo already exists.';

IF OBJECT_ID(N'inv.ProductCost', N'U') IS NULL
BEGIN
    CREATE TABLE inv.ProductCost
    (
        ProductID      INT NOT NULL
            CONSTRAINT PK_ProductCost PRIMARY KEY
            CONSTRAINT FK_ProductCost_Product REFERENCES cat.Product (ProductID) ON DELETE CASCADE,
        UnitCost       DECIMAL(12, 2) NOT NULL
            CONSTRAINT CK_ProductCost_UnitCost CHECK (UnitCost >= 0),
        UpdatedAt      DATETIME2(0) NOT NULL CONSTRAINT DF_ProductCost_UpdatedAt DEFAULT (SYSDATETIME())
    );
    PRINT 'Created inv.ProductCost.';
END
ELSE PRINT 'inv.ProductCost already exists.';

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_InventoryTransaction_Date'
               AND object_id = OBJECT_ID(N'inv.InventoryTransaction'))
BEGIN
    -- The Stock Movements screen reads by date.
    CREATE INDEX IX_InventoryTransaction_Date
        ON inv.InventoryTransaction (TransactionDate) INCLUDE (ProductID, TransactionType, Quantity);
    PRINT 'Indexed inv.InventoryTransaction by date.';
END

COMMIT TRANSACTION;
PRINT 'Done.';
