SET XACT_ABORT ON;
BEGIN TRANSACTION;
IF OBJECT_ID('dbo.Customers') IS NULL
BEGIN
    CREATE TABLE dbo.Customers (
        Id uniqueidentifier NOT NULL PRIMARY KEY, FullName nvarchar(100) NOT NULL,
        Role nvarchar(20) NOT NULL CONSTRAINT CK_Customers_Role CHECK (Role = 'Customer'),
        Status nvarchar(20) NOT NULL, CreatedAtUtc datetime2 NOT NULL, UpdatedAtUtc datetime2 NOT NULL,
        RowVersion rowversion NOT NULL);
END;
IF OBJECT_ID('dbo.CustomerContacts') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerContacts (
        Id uniqueidentifier NOT NULL PRIMARY KEY, CustomerId uniqueidentifier NOT NULL REFERENCES dbo.Customers(Id),
        ContactType nvarchar(10) NOT NULL, NormalizedValue nvarchar(254) NOT NULL,
        VerifiedAtUtc datetime2 NOT NULL, IsPrimary bit NOT NULL, CreatedAtUtc datetime2 NOT NULL);
    CREATE UNIQUE INDEX IX_CustomerContacts_ContactType_NormalizedValue ON dbo.CustomerContacts(ContactType, NormalizedValue);
    CREATE UNIQUE INDEX IX_CustomerContacts_CustomerId_ContactType ON dbo.CustomerContacts(CustomerId, ContactType) WHERE IsPrimary = 1;
END;
IF OBJECT_ID('dbo.CustomerAddresses') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerAddresses (
        Id uniqueidentifier NOT NULL PRIMARY KEY, CustomerId uniqueidentifier NOT NULL REFERENCES dbo.Customers(Id),
        Label nvarchar(30) NULL, RecipientName nvarchar(100) NOT NULL, RecipientPhone nvarchar(20) NOT NULL,
        AddressLine1 nvarchar(200) NOT NULL, AddressLine2 nvarchar(200) NULL, Landmark nvarchar(150) NULL,
        City nvarchar(100) NOT NULL, District nvarchar(100) NULL, State nvarchar(100) NOT NULL,
        Pincode char(6) NOT NULL, IsDefault bit NOT NULL, CreatedAtUtc datetime2 NOT NULL, UpdatedAtUtc datetime2 NOT NULL,
        RowVersion rowversion NOT NULL);
    CREATE INDEX IX_CustomerAddresses_CustomerId ON dbo.CustomerAddresses(CustomerId);
    CREATE UNIQUE INDEX IX_CustomerAddresses_CustomerId_IsDefault ON dbo.CustomerAddresses(CustomerId, IsDefault) WHERE IsDefault = 1;
END;
IF OBJECT_ID('dbo.CustomerSessions') IS NULL
BEGIN
    CREATE TABLE dbo.CustomerSessions (
        Id uniqueidentifier NOT NULL PRIMARY KEY, CustomerId uniqueidentifier NOT NULL REFERENCES dbo.Customers(Id),
        TokenHash binary(32) NOT NULL, CreatedAtUtc datetime2 NOT NULL, LastSeenAtUtc datetime2 NOT NULL,
        ExpiresAtUtc datetime2 NOT NULL, RevokedAtUtc datetime2 NULL);
    CREATE UNIQUE INDEX IX_CustomerSessions_TokenHash ON dbo.CustomerSessions(TokenHash);
    CREATE INDEX IX_CustomerSessions_CustomerId ON dbo.CustomerSessions(CustomerId);
END;
IF OBJECT_ID('dbo.VerificationChallenges') IS NULL
BEGIN
    CREATE TABLE dbo.VerificationChallenges (
        Id uniqueidentifier NOT NULL PRIMARY KEY, CustomerId uniqueidentifier NULL REFERENCES dbo.Customers(Id),
        Purpose nvarchar(30) NOT NULL, ContactType nvarchar(10) NOT NULL, NormalizedDestination nvarchar(254) NOT NULL,
        CodeVerifier binary(32) NOT NULL, BrowserTokenHash binary(32) NOT NULL, ExpiresAtUtc datetime2 NOT NULL,
        FailedAttempts int NOT NULL, ConsumedAtUtc datetime2 NULL, CreatedAtUtc datetime2 NOT NULL);
    CREATE INDEX IX_VerificationChallenges_ContactType_NormalizedDestination_CreatedAtUtc ON dbo.VerificationChallenges(ContactType, NormalizedDestination, CreatedAtUtc);
    CREATE INDEX IX_VerificationChallenges_ExpiresAtUtc ON dbo.VerificationChallenges(ExpiresAtUtc);
END;
IF COL_LENGTH('dbo.Orders', 'CustomerId') IS NULL
    ALTER TABLE dbo.Orders ADD CustomerId uniqueidentifier NULL;
IF COL_LENGTH('dbo.Orders', 'SourceAddressId') IS NULL
    ALTER TABLE dbo.Orders ADD SourceAddressId uniqueidentifier NULL;
IF COL_LENGTH('dbo.Orders', 'DeliveryPincode') IS NULL
    ALTER TABLE dbo.Orders ADD DeliveryPincode char(6) NULL;
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Orders_Customers_CustomerId')
    EXEC('ALTER TABLE dbo.Orders ADD CONSTRAINT FK_Orders_Customers_CustomerId FOREIGN KEY(CustomerId) REFERENCES dbo.Customers(Id)');
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Orders_CustomerAddresses_SourceAddressId')
    EXEC('ALTER TABLE dbo.Orders ADD CONSTRAINT FK_Orders_CustomerAddresses_SourceAddressId FOREIGN KEY(SourceAddressId) REFERENCES dbo.CustomerAddresses(Id) ON DELETE SET NULL');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_CustomerId' AND object_id = OBJECT_ID('dbo.Orders'))
    EXEC('CREATE INDEX IX_Orders_CustomerId ON dbo.Orders(CustomerId)');
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Orders_SourceAddressId' AND object_id = OBJECT_ID('dbo.Orders'))
    EXEC('CREATE INDEX IX_Orders_SourceAddressId ON dbo.Orders(SourceAddressId)');
COMMIT;
