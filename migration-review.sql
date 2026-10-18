IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

CREATE TABLE [dbo].[Categories] (
    [CategoryId] uniqueidentifier NOT NULL,
    [CategoryName] nvarchar(150) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] bigint NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] bigint NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    [DeletedBy] bigint NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([CategoryId])
);
GO

CREATE TABLE [dbo].[Products] (
    [ProductId] uniqueidentifier NOT NULL,
    [ProductCode] nvarchar(100) NOT NULL,
    [ProductName] nvarchar(250) NOT NULL,
    [PartName] nvarchar(250) NULL,
    [CategoryId] uniqueidentifier NOT NULL,
    [CarCompany] nvarchar(150) NULL,
    [Unit] nvarchar(50) NOT NULL,
    [SellingPrice] decimal(18,3) NOT NULL,
    [VATApplicable] bit NOT NULL,
    [RestockLevel] decimal(18,3) NOT NULL,
    [MinimumStock] decimal(18,3) NOT NULL,
    [IsActive] bit NOT NULL DEFAULT CAST(1 AS bit),
    [CreatedAt] datetime2 NOT NULL,
    [CreatedBy] bigint NULL,
    [UpdatedAt] datetime2 NULL,
    [UpdatedBy] bigint NULL,
    [IsDeleted] bit NOT NULL,
    [DeletedAt] datetime2 NULL,
    [DeletedBy] bigint NULL,
    CONSTRAINT [PK_Products] PRIMARY KEY ([ProductId]),
    CONSTRAINT [CK_Products_MinimumStock] CHECK ([MinimumStock] >= 0),
    CONSTRAINT [CK_Products_RestockLevel] CHECK ([RestockLevel] >= 0),
    CONSTRAINT [CK_Products_SellingPrice] CHECK ([SellingPrice] >= 0),
    CONSTRAINT [FK_Products_Categories] FOREIGN KEY ([CategoryId]) REFERENCES [dbo].[Categories] ([CategoryId]) ON DELETE NO ACTION
);
GO

CREATE TABLE [dbo].[ProductBarcodes] (
    [ProductBarcodeId] bigint NOT NULL IDENTITY,
    [ProductId] uniqueidentifier NOT NULL,
    [Barcode] nvarchar(150) NOT NULL,
    [IsPrimary] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ProductBarcodes] PRIMARY KEY ([ProductBarcodeId]),
    CONSTRAINT [FK_ProductBarcodes_Products] FOREIGN KEY ([ProductId]) REFERENCES [dbo].[Products] ([ProductId]) ON DELETE NO ACTION
);
GO

CREATE UNIQUE INDEX [UQ_Categories_CategoryName] ON [dbo].[Categories] ([CategoryName]);
GO

CREATE INDEX [IX_ProductBarcodes_ProductId] ON [dbo].[ProductBarcodes] ([ProductId]);
GO

CREATE UNIQUE INDEX [UQ_ProductBarcodes_Barcode] ON [dbo].[ProductBarcodes] ([Barcode]);
GO

CREATE INDEX [IX_Products_CarCompany] ON [dbo].[Products] ([CarCompany]);
GO

CREATE INDEX [IX_Products_CategoryId] ON [dbo].[Products] ([CategoryId]);
GO

CREATE UNIQUE INDEX [UQ_Products_ProductCode] ON [dbo].[Products] ([ProductCode]);
GO

INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
VALUES (N'20261018081246_ConvertCategoryAndProductIdsToGuid', N'8.0.22');
GO

COMMIT;
GO

