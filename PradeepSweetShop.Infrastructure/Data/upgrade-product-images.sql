SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.ProductImages') IS NULL
BEGIN
    CREATE TABLE dbo.ProductImages (
        Id int IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ProductId int NOT NULL REFERENCES dbo.Products(Id) ON DELETE CASCADE,
        Url nvarchar(2000) NOT NULL,
        SortOrder int NOT NULL CONSTRAINT DF_ProductImages_SortOrder DEFAULT (0),
        CreatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ProductImages_CreatedAtUtc DEFAULT (SYSUTCDATETIME()));
    CREATE INDEX IX_ProductImages_ProductId_SortOrder ON dbo.ProductImages(ProductId, SortOrder);

    INSERT INTO dbo.ProductImages (ProductId, Url, SortOrder, CreatedAtUtc)
    SELECT p.Id, p.ImageUrl, 0, SYSUTCDATETIME()
    FROM dbo.Products p
    WHERE p.ImageUrl IS NOT NULL AND LTRIM(RTRIM(p.ImageUrl)) <> '';
END;
COMMIT;
