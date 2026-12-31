SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.ShopStatus') IS NULL
BEGIN
    CREATE TABLE dbo.ShopStatus (
        Id int NOT NULL PRIMARY KEY CONSTRAINT CK_ShopStatus_Singleton CHECK (Id = 1),
        IsOpen bit NOT NULL CONSTRAINT DF_ShopStatus_IsOpen DEFAULT (1),
        ClosedMessage nvarchar(250) NULL,
        UpdatedAtUtc datetime2 NOT NULL CONSTRAINT DF_ShopStatus_UpdatedAtUtc DEFAULT (SYSUTCDATETIME()),
        RowVersion rowversion NOT NULL);
    INSERT INTO dbo.ShopStatus (Id, IsOpen, ClosedMessage, UpdatedAtUtc)
    VALUES (1, 1, NULL, SYSUTCDATETIME());
END;
COMMIT;
