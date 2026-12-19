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
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126124343_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126124343_InitialCreate', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [DisplayName] nvarchar(max) NULL,
        [Role] nvarchar(max) NOT NULL,
        [TotpEnabled] bit NOT NULL,
        [TotpSecret] nvarchar(max) NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UserId] nvarchar(max) NULL,
        [UserName] nvarchar(max) NULL,
        [Action] nvarchar(max) NOT NULL,
        [Resource] nvarchar(max) NOT NULL,
        [EntityId] nvarchar(max) NULL,
        [Summary] nvarchar(max) NULL,
        [StatusCode] int NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [RefreshTokens] (
        [Id] uniqueidentifier NOT NULL,
        [Token] nvarchar(max) NOT NULL,
        [UserId] nvarchar(max) NOT NULL,
        [ExpiresAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [Revoked] bit NOT NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126130022_AddIdentity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126130022_AddIdentity', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134142_AddClientsProducts'
)
BEGIN
    CREATE TABLE [Clients] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [City] nvarchar(max) NOT NULL,
        [Pin] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [Country] nvarchar(max) NOT NULL,
        [Gstin] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [IsSEZ] bit NOT NULL,
        [PreferredPaperSize] nvarchar(max) NOT NULL,
        [PreferredCurrency] nvarchar(max) NOT NULL,
        [AutoPrint] bit NOT NULL,
        [Route] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Clients] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134142_AddClientsProducts'
)
BEGIN
    CREATE TABLE [Products] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Hsn] nvarchar(max) NOT NULL,
        [PurchasePrice] decimal(18,2) NOT NULL,
        [SellingPrice] decimal(18,2) NOT NULL,
        [Rate] decimal(18,2) NOT NULL,
        [TaxPercent] decimal(18,2) NOT NULL,
        [Unit] nvarchar(max) NOT NULL,
        [Stock] decimal(18,2) NOT NULL,
        [MinStock] decimal(18,2) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [ExpiryTracking] nvarchar(max) NOT NULL,
        [ShelfLifeDays] int NOT NULL,
        [WarningDays] int NOT NULL,
        [MinSaleableDays] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Products] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134142_AddClientsProducts'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126134142_AddClientsProducts', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var nvarchar(max);
    SELECT @var = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'TaxPercent');
    IF @var IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var + ';');
    ALTER TABLE [Products] ALTER COLUMN [TaxPercent] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var1 nvarchar(max);
    SELECT @var1 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'Stock');
    IF @var1 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var1 + ';');
    ALTER TABLE [Products] ALTER COLUMN [Stock] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var2 nvarchar(max);
    SELECT @var2 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'SellingPrice');
    IF @var2 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var2 + ';');
    ALTER TABLE [Products] ALTER COLUMN [SellingPrice] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var3 nvarchar(max);
    SELECT @var3 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'Rate');
    IF @var3 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var3 + ';');
    ALTER TABLE [Products] ALTER COLUMN [Rate] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var4 nvarchar(max);
    SELECT @var4 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'PurchasePrice');
    IF @var4 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var4 + ';');
    ALTER TABLE [Products] ALTER COLUMN [PurchasePrice] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    DECLARE @var5 nvarchar(max);
    SELECT @var5 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Products]') AND [c].[name] = N'MinStock');
    IF @var5 IS NOT NULL EXEC(N'ALTER TABLE [Products] DROP CONSTRAINT ' + @var5 + ';');
    ALTER TABLE [Products] ALTER COLUMN [MinStock] decimal(18,4) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126134711_ConfigureDecimalPrecision'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126134711_ConfigureDecimalPrecision', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126135614_AddPurchases'
)
BEGIN
    CREATE TABLE [Purchases] (
        [Id] uniqueidentifier NOT NULL,
        [Date] datetime2 NOT NULL,
        [SupplierName] nvarchar(max) NOT NULL,
        [SupplierAddress] nvarchar(max) NOT NULL,
        [SupplierGstin] nvarchar(max) NOT NULL,
        [InvoiceNumber] nvarchar(max) NOT NULL,
        [TotalAmount] decimal(18,4) NOT NULL,
        [TotalTax] decimal(18,4) NOT NULL,
        [TaxableAmount] decimal(18,4) NOT NULL,
        [ApplyRoundOff] bit NOT NULL,
        [RoundOff] decimal(18,4) NOT NULL,
        [PricesIncludeTax] bit NOT NULL,
        [Interstate] bit NOT NULL,
        [PaymentStatus] nvarchar(max) NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Purchases] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126135614_AddPurchases'
)
BEGIN
    CREATE TABLE [PurchaseItems] (
        [Id] uniqueidentifier NOT NULL,
        [PurchaseId] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Hsn] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [TaxPercent] decimal(18,4) NOT NULL,
        [CessPercent] decimal(18,4) NOT NULL,
        CONSTRAINT [PK_PurchaseItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseItems_Purchases_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [Purchases] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126135614_AddPurchases'
)
BEGIN
    CREATE INDEX [IX_PurchaseItems_PurchaseId] ON [PurchaseItems] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126135614_AddPurchases'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126135614_AddPurchases', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    CREATE TABLE [Invoices] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceNumber] nvarchar(max) NOT NULL,
        [InvoiceType] nvarchar(max) NOT NULL,
        [ClientId] uniqueidentifier NULL,
        [ClientNameSnapshot] nvarchar(max) NOT NULL,
        [InvoiceDate] datetime2 NOT NULL,
        [DueDate] datetime2 NULL,
        [Currency] nvarchar(max) NOT NULL,
        [Subtotal] decimal(18,4) NOT NULL,
        [TotalDiscount] decimal(18,4) NOT NULL,
        [TaxableAmount] decimal(18,4) NOT NULL,
        [Cgst] decimal(18,4) NOT NULL,
        [Sgst] decimal(18,4) NOT NULL,
        [Utgst] decimal(18,4) NOT NULL,
        [Igst] decimal(18,4) NOT NULL,
        [Cess] decimal(18,4) NOT NULL,
        [TcsAmount] decimal(18,4) NOT NULL,
        [TdsAmount] decimal(18,4) NOT NULL,
        [RoundOff] decimal(18,4) NOT NULL,
        [InvoiceDiscountAmount] decimal(18,4) NOT NULL,
        [InvoiceDiscountType] nvarchar(max) NOT NULL,
        [InvoiceDiscountValue] decimal(18,4) NOT NULL,
        [Total] decimal(18,4) NOT NULL,
        [NetReceivable] decimal(18,4) NOT NULL,
        [TotalTaxAmount] decimal(18,4) NOT NULL,
        [IsInterstate] bit NOT NULL,
        [IsIntraUT] bit NOT NULL,
        [TaxInclusive] bit NOT NULL,
        [PaymentStatus] nvarchar(max) NOT NULL,
        [PaidAmount] decimal(18,4) NOT NULL,
        [DocumentSnapshot] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Invoices] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    CREATE TABLE [InvoiceItems] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [ProductNameSnapshot] nvarchar(max) NOT NULL,
        [HsnCodeSnapshot] nvarchar(max) NOT NULL,
        [Unit] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [Discount] decimal(18,4) NOT NULL,
        [DiscountType] nvarchar(max) NOT NULL,
        [TaxPercent] decimal(18,4) NOT NULL,
        [CessPercent] decimal(18,4) NOT NULL,
        [Taxable] decimal(18,4) NOT NULL,
        [Tax] decimal(18,4) NOT NULL,
        [Cess] decimal(18,4) NOT NULL,
        [LineTotal] decimal(18,4) NOT NULL,
        CONSTRAINT [PK_InvoiceItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoiceItems_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    CREATE TABLE [InvoicePayments] (
        [Id] uniqueidentifier NOT NULL,
        [InvoiceId] uniqueidentifier NOT NULL,
        [PaymentDate] datetime2 NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [PaymentMode] nvarchar(max) NOT NULL,
        [ReferenceNumber] nvarchar(max) NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_InvoicePayments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_InvoicePayments_Invoices_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [Invoices] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    CREATE INDEX [IX_InvoiceItems_InvoiceId] ON [InvoiceItems] ([InvoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    CREATE INDEX [IX_InvoicePayments_InvoiceId] ON [InvoicePayments] ([InvoiceId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126152941_AddInvoices'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126152941_AddInvoices', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126154316_AddReceiptsExpenses'
)
BEGIN
    CREATE TABLE [Expenses] (
        [Id] uniqueidentifier NOT NULL,
        [Date] datetime2 NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Category] nvarchar(max) NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [GstAmount] decimal(18,4) NOT NULL,
        [GstPercent] decimal(18,4) NOT NULL,
        [VendorName] nvarchar(max) NOT NULL,
        [VendorGstin] nvarchar(max) NOT NULL,
        [InvoiceNo] nvarchar(max) NOT NULL,
        [PaymentMode] nvarchar(max) NOT NULL,
        [Interstate] bit NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Expenses] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126154316_AddReceiptsExpenses'
)
BEGIN
    CREATE TABLE [Receipts] (
        [Id] uniqueidentifier NOT NULL,
        [Date] datetime2 NOT NULL,
        [ReceiptNo] nvarchar(max) NOT NULL,
        [ClientName] nvarchar(max) NOT NULL,
        [ClientAddress] nvarchar(max) NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [PaymentMode] nvarchar(max) NOT NULL,
        [ReferenceNo] nvarchar(max) NOT NULL,
        [AgainstInvoice] nvarchar(max) NULL,
        [InvoiceId] uniqueidentifier NULL,
        [BillId] nvarchar(max) NULL,
        [Note] nvarchar(max) NOT NULL,
        [Currency] nvarchar(max) NOT NULL,
        [Source] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Receipts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126154316_AddReceiptsExpenses'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126154316_AddReceiptsExpenses', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE TABLE [ReturnOrders] (
        [Id] uniqueidentifier NOT NULL,
        [ReturnNumber] nvarchar(max) NOT NULL,
        [InvoiceId] uniqueidentifier NULL,
        [InvoiceNumber] nvarchar(max) NOT NULL,
        [ClientId] uniqueidentifier NULL,
        [ClientNameSnapshot] nvarchar(max) NOT NULL,
        [ReturnDate] datetime2 NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [Total] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ReturnOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE TABLE [SalesOrders] (
        [Id] uniqueidentifier NOT NULL,
        [OrderNumber] nvarchar(max) NOT NULL,
        [ClientId] uniqueidentifier NULL,
        [ClientNameSnapshot] nvarchar(max) NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Total] decimal(18,4) NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE TABLE [ReturnOrderItems] (
        [Id] uniqueidentifier NOT NULL,
        [ReturnOrderId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [ProductNameSnapshot] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [TaxPercent] decimal(18,4) NOT NULL,
        [LineTotal] decimal(18,4) NOT NULL,
        CONSTRAINT [PK_ReturnOrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ReturnOrderItems_ReturnOrders_ReturnOrderId] FOREIGN KEY ([ReturnOrderId]) REFERENCES [ReturnOrders] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE TABLE [SalesOrderItems] (
        [Id] uniqueidentifier NOT NULL,
        [SalesOrderId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [ProductNameSnapshot] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [TaxPercent] decimal(18,4) NOT NULL,
        [LineTotal] decimal(18,4) NOT NULL,
        CONSTRAINT [PK_SalesOrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SalesOrderItems_SalesOrders_SalesOrderId] FOREIGN KEY ([SalesOrderId]) REFERENCES [SalesOrders] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE INDEX [IX_ReturnOrderItems_ReturnOrderId] ON [ReturnOrderItems] ([ReturnOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    CREATE INDEX [IX_SalesOrderItems_SalesOrderId] ON [SalesOrderItems] ([SalesOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126163841_AddOrders'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126163841_AddOrders', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126171855_AddDeliveries'
)
BEGIN
    CREATE TABLE [Deliveries] (
        [Id] uniqueidentifier NOT NULL,
        [BillId] uniqueidentifier NULL,
        [InvoiceNumber] nvarchar(max) NOT NULL,
        [ClientName] nvarchar(max) NOT NULL,
        [TotalAmount] decimal(18,4) NOT NULL,
        [DeliveryPersonId] uniqueidentifier NULL,
        [DeliveryPersonName] nvarchar(max) NOT NULL,
        [OutDate] datetime2 NULL,
        [Note] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Purpose] nvarchar(max) NOT NULL,
        [PaymentOutcome] nvarchar(max) NOT NULL,
        [CollectedAmount] decimal(18,4) NOT NULL,
        [SettledAt] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Deliveries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126171855_AddDeliveries'
)
BEGIN
    CREATE TABLE [DeliveryPersons] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Active] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_DeliveryPersons] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261126171855_AddDeliveries'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261126171855_AddDeliveries', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127033808_AddProfileSettings'
)
BEGIN
    CREATE TABLE [ApplicationSettings] (
        [Id] uniqueidentifier NOT NULL,
        [Key] nvarchar(max) NOT NULL,
        [Value] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ApplicationSettings] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127033808_AddProfileSettings'
)
BEGIN
    CREATE TABLE [BusinessProfiles] (
        [Id] uniqueidentifier NOT NULL,
        [BusinessName] nvarchar(max) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [City] nvarchar(max) NOT NULL,
        [Pin] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [Country] nvarchar(max) NOT NULL,
        [Gstin] nvarchar(max) NOT NULL,
        [Pan] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [BankName] nvarchar(max) NOT NULL,
        [AccountNumber] nvarchar(max) NOT NULL,
        [Ifsc] nvarchar(max) NOT NULL,
        [UpiId] nvarchar(max) NOT NULL,
        [Logo] nvarchar(max) NOT NULL,
        [Signature] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_BusinessProfiles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127033808_AddProfileSettings'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127033808_AddProfileSettings', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127034856_AddInventory'
)
BEGIN
    CREATE TABLE [ProductBatches] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [BatchNumber] nvarchar(max) NOT NULL,
        [ManufacturingDate] datetime2 NULL,
        [ExpiryDate] datetime2 NULL,
        [SupplierName] nvarchar(max) NOT NULL,
        [SupplierGstin] nvarchar(max) NOT NULL,
        [PurchaseId] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [AvailableQty] decimal(18,4) NOT NULL,
        [ReturnedQty] decimal(18,4) NOT NULL,
        [WrittenOffQty] decimal(18,4) NOT NULL,
        [PurchaseRate] decimal(18,4) NOT NULL,
        [Mrp] decimal(18,4) NOT NULL,
        [SellingPrice] decimal(18,4) NOT NULL,
        [Blocked] bit NOT NULL,
        [Quarantined] bit NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ProductBatches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127034856_AddInventory'
)
BEGIN
    CREATE TABLE [StockMoves] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [FromGodown] uniqueidentifier NULL,
        [ToGodown] uniqueidentifier NULL,
        [Godown] uniqueidentifier NULL,
        [Delta] decimal(18,4) NOT NULL,
        [Qty] decimal(18,4) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [Date] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StockMoves] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127034856_AddInventory'
)
BEGIN
    CREATE TABLE [Templates] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Content] nvarchar(max) NOT NULL,
        [IsDefault] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Templates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127034856_AddInventory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127034856_AddInventory', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Advances] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [Date] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [RepaidAmount] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Advances] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [AttendanceLocks] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NULL,
        [FromDate] datetime2 NOT NULL,
        [ToDate] datetime2 NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AttendanceLocks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [AttendanceRecords] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [Date] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_AttendanceRecords] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Departments] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Departments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Designations] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Designations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Employees] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Role] nvarchar(max) NOT NULL,
        [MonthlySalary] decimal(18,4) NOT NULL,
        [Doj] datetime2 NULL,
        [Active] bit NOT NULL,
        [DepartmentId] uniqueidentifier NULL,
        [DesignationId] uniqueidentifier NULL,
        [ShiftId] uniqueidentifier NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Employees] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Holidays] (
        [Id] uniqueidentifier NOT NULL,
        [Date] datetime2 NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Holidays] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [LeaveBalances] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [LeaveTypeId] uniqueidentifier NOT NULL,
        [Year] int NOT NULL,
        [Balance] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_LeaveBalances] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [LeaveRequests] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [LeaveTypeId] uniqueidentifier NOT NULL,
        [FromDate] datetime2 NOT NULL,
        [ToDate] datetime2 NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Reason] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_LeaveRequests] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [LeaveTypes] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [DaysPerYear] int NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_LeaveTypes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [PayrollPeriods] (
        [Id] uniqueidentifier NOT NULL,
        [Year] int NOT NULL,
        [Month] int NOT NULL,
        [StartDate] datetime2 NULL,
        [EndDate] datetime2 NULL,
        [Status] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PayrollPeriods] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [PayrollRuns] (
        [Id] uniqueidentifier NOT NULL,
        [PayrollPeriodId] uniqueidentifier NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [ApprovedAt] datetime2 NULL,
        [FinalizedAt] datetime2 NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PayrollRuns] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [PayrollSettlements] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [SeparationDate] datetime2 NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PayrollSettlements] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Payslips] (
        [Id] uniqueidentifier NOT NULL,
        [PayrollRunId] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [Gross] decimal(18,4) NOT NULL,
        [Deductions] decimal(18,4) NOT NULL,
        [Net] decimal(18,4) NOT NULL,
        [BreakdownJson] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Payslips] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [SalaryComponents] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Type] nvarchar(max) NOT NULL,
        [DefaultAmount] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalaryComponents] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [SalaryPayments] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [PayrollRunId] uniqueidentifier NULL,
        [Amount] decimal(18,4) NOT NULL,
        [Date] datetime2 NOT NULL,
        [Mode] nvarchar(max) NOT NULL,
        [ReferenceNo] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalaryPayments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [SalaryStructures] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [ComponentsJson] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalaryStructures] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [Shifts] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Start] time NULL,
        [End] time NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Shifts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    CREATE TABLE [StatutoryRules] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Value] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StatutoryRules] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127035150_AddHr'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127035150_AddHr', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127040100_AddRecurring'
)
BEGIN
    CREATE TABLE [RecurringInvoices] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Enabled] bit NOT NULL,
        [Frequency] nvarchar(max) NOT NULL,
        [Interval] int NOT NULL,
        [NextDate] datetime2 NULL,
        [EndMode] nvarchar(max) NOT NULL,
        [EndDate] datetime2 NULL,
        [MaxOccurrences] int NOT NULL,
        [Occurrences] int NOT NULL,
        [InvoiceSnapshotJson] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_RecurringInvoices] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127040100_AddRecurring'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127040100_AddRecurring', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127040816_AddGodowns'
)
BEGIN
    CREATE TABLE [Godowns] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Godowns] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127040816_AddGodowns'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127040816_AddGodowns', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127062247_AddGodownStock'
)
BEGIN
    CREATE TABLE [GodownStocks] (
        [Id] uniqueidentifier NOT NULL,
        [GodownId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GodownStocks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127062247_AddGodownStock'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127062247_AddGodownStock', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127122212_AddJournal'
)
BEGIN
    CREATE TABLE [JournalEntries] (
        [Id] uniqueidentifier NOT NULL,
        [LegacyId] nvarchar(max) NOT NULL,
        [Date] datetime2 NOT NULL,
        [Ref] nvarchar(max) NOT NULL,
        [RefType] nvarchar(max) NOT NULL,
        [Narration] nvarchar(max) NOT NULL,
        [TotalDebit] decimal(18,4) NOT NULL,
        [TotalCredit] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_JournalEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127122212_AddJournal'
)
BEGIN
    CREATE TABLE [JournalLines] (
        [Id] uniqueidentifier NOT NULL,
        [JournalEntryId] uniqueidentifier NOT NULL,
        [Account] nvarchar(max) NOT NULL,
        [Debit] decimal(18,4) NOT NULL,
        [Credit] decimal(18,4) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_JournalLines] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_JournalLines_JournalEntries_JournalEntryId] FOREIGN KEY ([JournalEntryId]) REFERENCES [JournalEntries] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127122212_AddJournal'
)
BEGIN
    CREATE INDEX [IX_JournalLines_JournalEntryId] ON [JournalLines] ([JournalEntryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261127122212_AddJournal'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261127122212_AddJournal', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129052552_PurchasePayments'
)
BEGIN
    ALTER TABLE [Purchases] ADD [LastPaymentDate] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129052552_PurchasePayments'
)
BEGIN
    ALTER TABLE [Purchases] ADD [PaidAmount] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129052552_PurchasePayments'
)
BEGIN
    CREATE TABLE [PurchasePayments] (
        [Id] uniqueidentifier NOT NULL,
        [PurchaseId] uniqueidentifier NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [Mode] nvarchar(max) NOT NULL,
        [Date] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        CONSTRAINT [PK_PurchasePayments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchasePayments_Purchases_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [Purchases] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129052552_PurchasePayments'
)
BEGIN
    CREATE INDEX [IX_PurchasePayments_PurchaseId] ON [PurchasePayments] ([PurchaseId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129052552_PurchasePayments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129052552_PurchasePayments', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054218_CreditNoteReference'
)
BEGIN
    ALTER TABLE [Invoices] ADD [OriginalInvoiceRef] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129054218_CreditNoteReference'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129054218_CreditNoteReference', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [ClientGstinSnapshot] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [ClientIsSEZ] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [PlaceOfSupply] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [ReverseCharge] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [InvoicePayments] ADD [CreditSourceBillIds] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    ALTER TABLE [InvoicePayments] ADD [CreditTargetBillId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129082516_AddInvoiceGstnAndCreditFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129082516_AddInvoiceGstnAndCreditFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [SalaryPayments] ADD [LegacyId] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [SalaryPayments] ADD [Method] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [SalaryPayments] ADD [NetPayable] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [SalaryPayments] ADD [Status] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [Department] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [Designation] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [EmployeeName] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [LegacyId] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [PaidDays] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Payslips] ADD [UnpaidDays] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [PayrollRuns] ADD [LegacyId] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [PayrollRuns] ADD [TotalDeductions] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [PayrollRuns] ADD [TotalGrossEarnings] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [PayrollRuns] ADD [TotalNetPay] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [Accrued] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [Adjusted] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [CarryForward] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [LegacyId] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [OpeningBalance] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [Used] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Employees] ADD [EmploymentType] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Employees] ADD [LegacyId] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    ALTER TABLE [Employees] ADD [ReportingManager] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    EXEC(N'UPDATE [SalaryPayments] SET [Status] = ''pending'', [Method] = [Mode], [NetPayable] = [Amount] WHERE [Status] = N'''';');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129111819_AddHrPayrollReportSnapshots'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129111819_AddHrPayrollReportSnapshots', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129120634_AddInvoiceTrashAndRecurringLastGenerated'
)
BEGIN
    ALTER TABLE [RecurringInvoices] ADD [LastGenerated] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129120634_AddInvoiceTrashAndRecurringLastGenerated'
)
BEGIN
    ALTER TABLE [Invoices] ADD [IsTrashed] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129120634_AddInvoiceTrashAndRecurringLastGenerated'
)
BEGIN
    ALTER TABLE [Invoices] ADD [TrashedAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129120634_AddInvoiceTrashAndRecurringLastGenerated'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129120634_AddInvoiceTrashAndRecurringLastGenerated', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129160357_AddRefreshTokenHashAndFamily'
)
BEGIN
    ALTER TABLE [RefreshTokens] ADD [FamilyId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129160357_AddRefreshTokenHashAndFamily'
)
BEGIN
    ALTER TABLE [RefreshTokens] ADD [TokenHash] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129160357_AddRefreshTokenHashAndFamily'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129160357_AddRefreshTokenHashAndFamily', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129221754_AddTotpLastCounter'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [TotpLastCounter] bigint NOT NULL DEFAULT CAST(0 AS bigint);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261129221754_AddTotpLastCounter'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261129221754_AddTotpLastCounter', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050110_AddUserEmployeeId'
)
BEGIN
    ALTER TABLE [AspNetUsers] ADD [EmployeeId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050110_AddUserEmployeeId'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130050110_AddUserEmployeeId', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050135_AppendOnlyAudit'
)
BEGIN
    EXEC(N'CREATE OR ALTER TRIGGER [dbo].[AuditLogs_NoModify] ON [dbo].[AuditLogs]
    AFTER UPDATE, DELETE
    AS
    BEGIN
        SET NOCOUNT ON;
        IF ISNULL(CAST(SESSION_CONTEXT(N''HarishERP.AuditMaintenance'') AS nvarchar(8)), N''0'') <> N''1''
        BEGIN
            THROW 50001, N''Tenant audit rows are append-only; use sp_PruneAuditLogs for retention.'', 1;
        END
    END;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050135_AppendOnlyAudit'
)
BEGIN
    EXEC(N'CREATE OR ALTER PROCEDURE [dbo].[sp_PruneAuditLogs]
        @OlderThanUtc datetime2,
        @Deleted int OUTPUT
    AS
    BEGIN
        SET NOCOUNT ON;
        EXEC sp_set_session_context @key = N''HarishERP.AuditMaintenance'', @value = N''1'';
        BEGIN TRY
            DELETE FROM [dbo].[AuditLogs] WHERE [CreatedAtUtc] < @OlderThanUtc;
            SET @Deleted = @@ROWCOUNT;
            EXEC sp_set_session_context @key = N''HarishERP.AuditMaintenance'', @value = NULL;
        END TRY
        BEGIN CATCH
            EXEC sp_set_session_context @key = N''HarishERP.AuditMaintenance'', @value = NULL;
            THROW;
        END CATCH
    END;');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130050135_AppendOnlyAudit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130050135_AppendOnlyAudit', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130051117_AddRecoveryCodes'
)
BEGIN
    CREATE TABLE [RecoveryCodes] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] nvarchar(max) NOT NULL,
        [CodeHash] nvarchar(max) NOT NULL,
        [UsedAtUtc] datetime2 NULL,
        CONSTRAINT [PK_RecoveryCodes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130051117_AddRecoveryCodes'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130051117_AddRecoveryCodes', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072936_ImportPaymentHistory'
)
BEGIN
    ALTER TABLE [Receipts] ADD [LegacyId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072936_ImportPaymentHistory'
)
BEGIN
    ALTER TABLE [InvoicePayments] ADD [LegacyId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072936_ImportPaymentHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Receipts_LegacyId] ON [Receipts] ([LegacyId]) WHERE [LegacyId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072936_ImportPaymentHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_InvoicePayments_LegacyId] ON [InvoicePayments] ([LegacyId]) WHERE [LegacyId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130072936_ImportPaymentHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130072936_ImportPaymentHistory', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130075432_AddReceiptIdempotency'
)
BEGIN
    CREATE TABLE [ReceiptCommands] (
        [Id] uniqueidentifier NOT NULL,
        [KeyHash] nvarchar(64) NOT NULL,
        [ResultJson] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ReceiptCommands] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130075432_AddReceiptIdempotency'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReceiptCommands_KeyHash] ON [ReceiptCommands] ([KeyHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130075432_AddReceiptIdempotency'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130075432_AddReceiptIdempotency', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    ALTER TABLE [DeliveryPersons] ADD [LegacyId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [LegacyId] nvarchar(450) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [LegacySnapshotJson] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_DeliveryPersons_LegacyId] ON [DeliveryPersons] ([LegacyId]) WHERE [LegacyId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Deliveries_LegacyId] ON [Deliveries] ([LegacyId]) WHERE [LegacyId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130080720_ImportDeliveries'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130080720_ImportDeliveries', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130082411_UniqueActiveInvoiceNumber'
)
BEGIN
    DECLARE @var6 nvarchar(max);
    SELECT @var6 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[Invoices]') AND [c].[name] = N'InvoiceNumber');
    IF @var6 IS NOT NULL EXEC(N'ALTER TABLE [Invoices] DROP CONSTRAINT ' + @var6 + ';');
    ALTER TABLE [Invoices] ALTER COLUMN [InvoiceNumber] nvarchar(450) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130082411_UniqueActiveInvoiceNumber'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Invoices_InvoiceNumber] ON [Invoices] ([InvoiceNumber]) WHERE [IsTrashed] = 0');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130082411_UniqueActiveInvoiceNumber'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130082411_UniqueActiveInvoiceNumber', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130085055_AddFinancialCommandIdempotency'
)
BEGIN
    CREATE TABLE [FinancialCommands] (
        [Id] uniqueidentifier NOT NULL,
        [KeyHash] nvarchar(64) NOT NULL,
        [Kind] nvarchar(max) NOT NULL,
        [ResultJson] nvarchar(max) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_FinancialCommands] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130085055_AddFinancialCommandIdempotency'
)
BEGIN
    CREATE UNIQUE INDEX [IX_FinancialCommands_KeyHash] ON [FinancialCommands] ([KeyHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130085055_AddFinancialCommandIdempotency'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130085055_AddFinancialCommandIdempotency', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130140234_AddAuditTenantAndRole'
)
BEGIN
    ALTER TABLE [AuditLogs] ADD [Role] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130140234_AddAuditTenantAndRole'
)
BEGIN
    ALTER TABLE [AuditLogs] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261130140234_AddAuditTenantAndRole'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261130140234_AddAuditTenantAndRole', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE TABLE [Notifications] (
        [Id] uniqueidentifier NOT NULL,
        [Kind] nvarchar(40) NOT NULL,
        [DedupeKey] nvarchar(200) NOT NULL,
        [Title] nvarchar(200) NOT NULL,
        [Body] nvarchar(max) NOT NULL,
        [Url] nvarchar(300) NOT NULL,
        [SentAtUtc] datetime2 NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE TABLE [PushSubscriptions] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [Endpoint] nvarchar(max) NOT NULL,
        [EndpointHash] nvarchar(64) NOT NULL,
        [P256dh] nvarchar(max) NOT NULL,
        [Auth] nvarchar(max) NOT NULL,
        [UserAgent] nvarchar(300) NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PushSubscriptions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Notifications_DedupeKey] ON [Notifications] ([DedupeKey]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE INDEX [IX_Notifications_SentAtUtc] ON [Notifications] ([SentAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PushSubscriptions_EndpointHash] ON [PushSubscriptions] ([EndpointHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    CREATE INDEX [IX_PushSubscriptions_UserId] ON [PushSubscriptions] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202122812_AddNotifications'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202122812_AddNotifications', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170659_AddLegacyUtilsParity'
)
BEGIN
    ALTER TABLE [Invoices] ADD [ExchangeRate] decimal(18,4) NOT NULL DEFAULT 1.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170659_AddLegacyUtilsParity'
)
BEGIN
    ALTER TABLE [InvoiceItems] ADD [BatchAllocationsJson] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170659_AddLegacyUtilsParity'
)
BEGIN
    ALTER TABLE [Clients] ADD [Group] nvarchar(max) NOT NULL DEFAULT N'Other';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203170659_AddLegacyUtilsParity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203170659_AddLegacyUtilsParity', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205122807_AddPurchaseOrders'
)
BEGIN
    CREATE TABLE [PurchaseOrders] (
        [Id] uniqueidentifier NOT NULL,
        [PurchaseOrderNumber] nvarchar(max) NOT NULL,
        [OrderDate] datetime2 NOT NULL,
        [ExpectedDate] datetime2 NULL,
        [SupplierName] nvarchar(max) NOT NULL,
        [SupplierAddress] nvarchar(max) NOT NULL,
        [SupplierGstin] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [ApplyRoundOff] bit NOT NULL,
        [PricesIncludeTax] bit NOT NULL,
        [Interstate] bit NOT NULL,
        [TaxableAmount] decimal(18,4) NOT NULL,
        [TotalTax] decimal(18,4) NOT NULL,
        [TotalAmount] decimal(18,4) NOT NULL,
        [RoundOff] decimal(18,4) NOT NULL,
        [Note] nvarchar(max) NOT NULL,
        [PurchaseId] uniqueidentifier NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PurchaseOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205122807_AddPurchaseOrders'
)
BEGIN
    CREATE TABLE [PurchaseOrderItems] (
        [Id] uniqueidentifier NOT NULL,
        [PurchaseOrderId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [Name] nvarchar(max) NOT NULL,
        [Hsn] nvarchar(max) NOT NULL,
        [Quantity] decimal(18,4) NOT NULL,
        [ReceivedQuantity] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [TaxPercent] decimal(18,4) NOT NULL,
        [CessPercent] decimal(18,4) NOT NULL,
        CONSTRAINT [PK_PurchaseOrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_PurchaseOrderItems_PurchaseOrders_PurchaseOrderId] FOREIGN KEY ([PurchaseOrderId]) REFERENCES [PurchaseOrders] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205122807_AddPurchaseOrders'
)
BEGIN
    CREATE INDEX [IX_PurchaseOrderItems_PurchaseOrderId] ON [PurchaseOrderItems] ([PurchaseOrderId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205122807_AddPurchaseOrders'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205122807_AddPurchaseOrders', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205145024_AddBranches'
)
BEGIN
    ALTER TABLE [StockMoves] ADD [BranchId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205145024_AddBranches'
)
BEGIN
    ALTER TABLE [GodownStocks] ADD [BranchId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205145024_AddBranches'
)
BEGIN
    ALTER TABLE [Godowns] ADD [BranchId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205145024_AddBranches'
)
BEGIN
    CREATE TABLE [Branches] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Code] nvarchar(max) NOT NULL,
        [Active] bit NOT NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205145024_AddBranches'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205145024_AddBranches', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Templates] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [StockMoves] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Shifts] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [SalesOrders] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [SalaryStructures] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [SalaryPayments] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [SalaryComponents] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [ReturnOrders] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [RecurringInvoices] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Receipts] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [ReceiptCommands] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [PushSubscriptions] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Purchases] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [PurchaseOrders] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Products] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [ProductBatches] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Payslips] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [PayrollSettlements] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [PayrollRuns] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [PayrollPeriods] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Notifications] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [LeaveTypes] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [LeaveRequests] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [LeaveBalances] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [JournalLines] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [JournalEntries] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Invoices] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Holidays] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [GodownStocks] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Godowns] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [FinancialCommands] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Expenses] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Employees] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Designations] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Departments] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [DeliveryPersons] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Clients] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [BusinessProfiles] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Branches] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [AttendanceRecords] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [AttendanceLocks] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [ApplicationSettings] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    ALTER TABLE [Advances] ADD [TenantKey] nvarchar(max) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205151630_AddTenantKey'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261205151630_AddTenantKey', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206111206_AddClientLut'
)
BEGIN
    ALTER TABLE [Clients] ADD [LutNumber] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206111206_AddClientLut'
)
BEGIN
    ALTER TABLE [Clients] ADD [LutValidUpto] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206111206_AddClientLut'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206111206_AddClientLut', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Products] ADD [AverageCost] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Products] ADD [ReorderQty] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Products] ADD [TrackSerial] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Products] ADD [ValuationMethod] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [ProductBatches] ADD [SerialNumbersJson] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceAckAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceAckNo] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceIrn] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceQrPayload] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceStatus] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EWayBillNo] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EWayBillStatus] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EWayBillValidUpto] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [LutNumberSnapshot] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [TaxSchemaVersion] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    CREATE TABLE [PricingSchemes] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(120) NOT NULL,
        [SchemeType] nvarchar(40) NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [BuyQty] decimal(18,4) NOT NULL,
        [FreeQty] decimal(18,4) NOT NULL,
        [DiscountPercent] decimal(18,4) NOT NULL,
        [ValidFrom] datetime2 NULL,
        [ValidTo] datetime2 NULL,
        [Active] bit NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PricingSchemes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    CREATE TABLE [ProductSerials] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [BatchId] uniqueidentifier NULL,
        [SerialNumber] nvarchar(100) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [InvoiceId] uniqueidentifier NULL,
        [PurchaseId] uniqueidentifier NULL,
        [SoldAtUtc] datetime2 NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ProductSerials] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ProductSerials_ProductId_SerialNumber] ON [ProductSerials] ([ProductId], [SerialNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206120332_AddInventoryAndInvoiceComplianceFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206120332_AddInventoryAndInvoiceComplianceFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [BomItems] (
        [Id] uniqueidentifier NOT NULL,
        [BomId] uniqueidentifier NOT NULL,
        [ComponentProductId] uniqueidentifier NOT NULL,
        [Qty] decimal(18,4) NOT NULL,
        [Uom] nvarchar(max) NOT NULL,
        [ScrapPercent] decimal(18,4) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_BomItems] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [Boms] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Version] nvarchar(max) NOT NULL,
        [Active] bit NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Boms] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [CrmLeads] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Company] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Source] nvarchar(max) NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CrmLeads] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [CrmOpportunities] (
        [Id] uniqueidentifier NOT NULL,
        [LeadId] uniqueidentifier NULL,
        [ClientId] uniqueidentifier NULL,
        [Title] nvarchar(max) NOT NULL,
        [Amount] decimal(18,4) NOT NULL,
        [Stage] nvarchar(max) NOT NULL,
        [CloseDate] datetime2 NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CrmOpportunities] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [Projects] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [ClientId] uniqueidentifier NULL,
        [Status] nvarchar(max) NOT NULL,
        [StartDate] datetime2 NULL,
        [DueDate] datetime2 NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Projects] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [ProjectTasks] (
        [Id] uniqueidentifier NOT NULL,
        [ProjectId] uniqueidentifier NOT NULL,
        [Title] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Assignee] nvarchar(max) NULL,
        [DueDate] datetime2 NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ProjectTasks] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [SubcontractOrders] (
        [Id] uniqueidentifier NOT NULL,
        [WorkOrderId] uniqueidentifier NOT NULL,
        [SupplierName] nvarchar(max) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [Qty] decimal(18,4) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [DueDate] datetime2 NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SubcontractOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [TimesheetEntries] (
        [Id] uniqueidentifier NOT NULL,
        [ProjectId] uniqueidentifier NULL,
        [TaskId] uniqueidentifier NULL,
        [EmployeeId] uniqueidentifier NULL,
        [Date] datetime2 NOT NULL,
        [Hours] decimal(18,4) NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TimesheetEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [WorkOrderOperations] (
        [Id] uniqueidentifier NOT NULL,
        [WorkOrderId] uniqueidentifier NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Sequence] int NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [MinutesPlanned] decimal(18,4) NOT NULL,
        [MinutesActual] decimal(18,4) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_WorkOrderOperations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    CREATE TABLE [WorkOrders] (
        [Id] uniqueidentifier NOT NULL,
        [BomId] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [QtyPlanned] decimal(18,4) NOT NULL,
        [QtyProduced] decimal(18,4) NOT NULL,
        [Status] nvarchar(max) NOT NULL,
        [StartDate] datetime2 NULL,
        [DueDate] datetime2 NULL,
        [BranchId] uniqueidentifier NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_WorkOrders] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206121335_AddManufacturingCrmProjects'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206121335_AddManufacturingCrmProjects', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EInvoiceCancelReason] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [EWayBillCancelReason] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    ALTER TABLE [Invoices] ADD [TransportPayloadJson] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    ALTER TABLE [InvoiceItems] ADD [FreeQty] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    ALTER TABLE [InvoiceItems] ADD [SerialNumbersJson] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261206131441_AddInvoiceComplianceChecklistFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261206131441_AddInvoiceComplianceChecklistFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StockMoves] ADD [TotalCost] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StockMoves] ADD [UnitCost] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [Active] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [Ceiling] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [Code] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [EffectiveFrom] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [FlatAmount] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [Rate] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [StatutoryRules] ADD [Threshold] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [EsiEmployee] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [EsiEmployer] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [OtherDeductions] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [PfEmployee] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [PfEmployer] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [ProfessionalTax] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    ALTER TABLE [Payslips] ADD [Tds] decimal(18,4) NOT NULL DEFAULT 0.0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    CREATE TABLE [InventoryCostLayers] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NOT NULL,
        [SourceType] nvarchar(40) NOT NULL,
        [SourceRef] nvarchar(120) NOT NULL,
        [QtyReceived] decimal(18,4) NOT NULL,
        [QtyRemaining] decimal(18,4) NOT NULL,
        [UnitCost] decimal(18,4) NOT NULL,
        [ReceivedOn] datetime2 NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_InventoryCostLayers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    CREATE TABLE [TaxRuleSets] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(120) NOT NULL,
        [EffectiveFrom] datetime2 NOT NULL,
        [Active] bit NOT NULL,
        [RulesJson] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TaxRuleSets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    CREATE INDEX [IX_InventoryCostLayers_ProductId_ReceivedOn] ON [InventoryCostLayers] ([ProductId], [ReceivedOn]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TaxRuleSets_Code] ON [TaxRuleSets] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207085458_AddInventoryCostLayersAndStatutoryFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261207085458_AddInventoryCostLayersAndStatutoryFields', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208033400_AddAttachments'
)
BEGIN
    CREATE TABLE [Attachments] (
        [Id] uniqueidentifier NOT NULL,
        [OwnerType] nvarchar(20) NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [FileName] nvarchar(260) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [SizeBytes] bigint NOT NULL,
        [StoredName] nvarchar(80) NOT NULL,
        [TenantKey] nvarchar(max) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Attachments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208033400_AddAttachments'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Attachments_OwnerType_OwnerId] ON [Attachments] ([OwnerType], [OwnerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208033400_AddAttachments'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261208033400_AddAttachments', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    ALTER TABLE [Purchases] ADD [SupplierId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [ConfigurationEntries] (
        [Id] uniqueidentifier NOT NULL,
        [Scope] nvarchar(20) NOT NULL,
        [ScopeRef] nvarchar(100) NULL,
        [Key] nvarchar(160) NOT NULL,
        [ValueJson] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ConfigurationEntries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [ConfigurationHistory] (
        [Id] uniqueidentifier NOT NULL,
        [EntryId] uniqueidentifier NOT NULL,
        [Scope] nvarchar(20) NOT NULL,
        [ScopeRef] nvarchar(max) NULL,
        [Key] nvarchar(160) NOT NULL,
        [Action] nvarchar(max) NOT NULL,
        [OldValueJson] nvarchar(max) NULL,
        [NewValueJson] nvarchar(max) NULL,
        [ChangedByUserId] nvarchar(max) NULL,
        [ChangedAtUtc] datetime2 NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ConfigurationHistory] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [Countries] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(2) NOT NULL,
        [Iso3] nvarchar(3) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [DialCode] nvarchar(8) NOT NULL,
        [CurrencyCode] nvarchar(3) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Countries] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [Currencies] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(3) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Symbol] nvarchar(max) NOT NULL,
        [DecimalPrecision] int NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Currencies] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [GstTaxRates] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Description] nvarchar(max) NOT NULL,
        [Rate] decimal(18,4) NOT NULL,
        [EffectiveFrom] datetime2 NOT NULL,
        [EffectiveTo] datetime2 NULL,
        [Source] nvarchar(200) NOT NULL,
        [SourceReference] nvarchar(300) NOT NULL,
        [PublishedAt] datetime2 NULL,
        [LastVerifiedAt] datetime2 NULL,
        [Version] int NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GstTaxRates] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [LedgerAccounts] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Name] nvarchar(160) NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [GroupCode] nvarchar(max) NULL,
        [IsGroup] bit NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_LedgerAccounts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [PaymentMethods] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(24) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PaymentMethods] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [ReferenceLookups] (
        [Id] uniqueidentifier NOT NULL,
        [Domain] nvarchar(40) NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [SortOrder] int NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ReferenceLookups] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [SeedHistory] (
        [Id] uniqueidentifier NOT NULL,
        [SeedName] nvarchar(120) NOT NULL,
        [Version] int NOT NULL,
        [RowsWritten] int NOT NULL,
        [AppliedAtUtc] datetime2 NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SeedHistory] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [StateRegions] (
        [Id] uniqueidentifier NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [Code] nvarchar(8) NOT NULL,
        [GstStateCode] nvarchar(2) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Kind] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_StateRegions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [Suppliers] (
        [Id] uniqueidentifier NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [Gstin] nvarchar(15) NOT NULL,
        [Pan] nvarchar(10) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [City] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [Country] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [PaymentTerms] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Suppliers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE TABLE [UnitsOfMeasurement] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(16) NOT NULL,
        [Name] nvarchar(max) NOT NULL,
        [Kind] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_UnitsOfMeasurement] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE INDEX [IX_ConfigurationEntries_Key] ON [ConfigurationEntries] ([Key]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ConfigurationEntries_TenantKey_Scope_ScopeRef_Key] ON [ConfigurationEntries] ([TenantKey], [Scope], [ScopeRef], [Key]) WHERE [Key] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE INDEX [IX_ConfigurationHistory_ChangedAtUtc] ON [ConfigurationHistory] ([ChangedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Countries_Code] ON [Countries] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Currencies_Code] ON [Currencies] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_GstTaxRates_TenantKey_Code_EffectiveFrom] ON [GstTaxRates] ([TenantKey], [Code], [EffectiveFrom]) WHERE [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_LedgerAccounts_TenantKey_Code] ON [LedgerAccounts] ([TenantKey], [Code]) WHERE [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_PaymentMethods_Code] ON [PaymentMethods] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReferenceLookups_Domain_Code] ON [ReferenceLookups] ([Domain], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_SeedHistory_SeedName] ON [SeedHistory] ([SeedName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StateRegions_CountryCode_Code] ON [StateRegions] ([CountryCode], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_StateRegions_CountryCode_GstStateCode] ON [StateRegions] ([CountryCode], [GstStateCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Suppliers_TenantKey_Gstin] ON [Suppliers] ([TenantKey], [Gstin]) WHERE [Gstin] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    CREATE UNIQUE INDEX [IX_UnitsOfMeasurement_Code] ON [UnitsOfMeasurement] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209044103_AddErpFoundation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209044103_AddErpFoundation', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DROP INDEX [IX_UnitsOfMeasurement_Code] ON [UnitsOfMeasurement];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DROP INDEX [IX_ReferenceLookups_Domain_Code] ON [ReferenceLookups];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DROP INDEX [IX_PaymentMethods_Code] ON [PaymentMethods];
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DECLARE @var7 nvarchar(max);
    SELECT @var7 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[UnitsOfMeasurement]') AND [c].[name] = N'Name');
    IF @var7 IS NOT NULL EXEC(N'ALTER TABLE [UnitsOfMeasurement] DROP CONSTRAINT ' + @var7 + ';');
    ALTER TABLE [UnitsOfMeasurement] ALTER COLUMN [Name] nvarchar(160) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DECLARE @var8 nvarchar(max);
    SELECT @var8 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[ReferenceLookups]') AND [c].[name] = N'Name');
    IF @var8 IS NOT NULL EXEC(N'ALTER TABLE [ReferenceLookups] DROP CONSTRAINT ' + @var8 + ';');
    ALTER TABLE [ReferenceLookups] ALTER COLUMN [Name] nvarchar(160) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    DECLARE @var9 nvarchar(max);
    SELECT @var9 = QUOTENAME([d].[name])
    FROM [sys].[default_constraints] [d]
    INNER JOIN [sys].[columns] [c] ON [d].[parent_column_id] = [c].[column_id] AND [d].[parent_object_id] = [c].[object_id]
    WHERE ([d].[parent_object_id] = OBJECT_ID(N'[PaymentMethods]') AND [c].[name] = N'Name');
    IF @var9 IS NOT NULL EXEC(N'ALTER TABLE [PaymentMethods] DROP CONSTRAINT ' + @var9 + ';');
    ALTER TABLE [PaymentMethods] ALTER COLUMN [Name] nvarchar(120) NOT NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_UnitsOfMeasurement_Code] ON [UnitsOfMeasurement] ([Code]) WHERE [TenantKey] IS NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_UnitsOfMeasurement_TenantKey_Code] ON [UnitsOfMeasurement] ([TenantKey], [Code]) WHERE [TenantKey] IS NOT NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ReferenceLookups_Domain_Code] ON [ReferenceLookups] ([Domain], [Code]) WHERE [TenantKey] IS NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_ReferenceLookups_TenantKey_Domain_Code] ON [ReferenceLookups] ([TenantKey], [Domain], [Code]) WHERE [TenantKey] IS NOT NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PaymentMethods_Code] ON [PaymentMethods] ([Code]) WHERE [TenantKey] IS NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PaymentMethods_TenantKey_Code] ON [PaymentMethods] ([TenantKey], [Code]) WHERE [TenantKey] IS NOT NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209045652_AddReferenceTenantOverrides'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209045652_AddReferenceTenantOverrides', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    ALTER TABLE [UnitsOfMeasurement] ADD [GstUqcCode] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    ALTER TABLE [UnitsOfMeasurement] ADD [Symbol] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    ALTER TABLE [StateRegions] ADD [LgdCode] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [Districts] (
        [Id] uniqueidentifier NOT NULL,
        [StateRegionId] uniqueidentifier NOT NULL,
        [LgdCode] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [NameLocal] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Districts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [GstNotifications] (
        [Id] uniqueidentifier NOT NULL,
        [NotificationNumber] nvarchar(120) NOT NULL,
        [NotificationDate] datetime2 NOT NULL,
        [EffectiveFrom] datetime2 NOT NULL,
        [SourceUrl] nvarchar(1000) NOT NULL,
        [SourceDocumentHash] nvarchar(max) NOT NULL,
        [VerificationStatus] nvarchar(30) NOT NULL,
        [VerifiedAtUtc] datetime2 NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_GstNotifications] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [HsnSacCodes] (
        [Id] uniqueidentifier NOT NULL,
        [Kind] nvarchar(5) NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [ParentCode] nvarchar(20) NOT NULL,
        [Description] nvarchar(500) NOT NULL,
        [EffectiveFrom] datetime2 NULL,
        [EffectiveTo] datetime2 NULL,
        [Source] nvarchar(200) NOT NULL,
        [SourceReference] nvarchar(300) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_HsnSacCodes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [ImportBatches] (
        [Id] uniqueidentifier NOT NULL,
        [DatasetCode] nvarchar(40) NOT NULL,
        [SourceName] nvarchar(200) NOT NULL,
        [SourceVersion] nvarchar(80) NOT NULL,
        [SourceUrl] nvarchar(1000) NOT NULL,
        [License] nvarchar(200) NOT NULL,
        [FileName] nvarchar(300) NOT NULL,
        [FileHash] nvarchar(64) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [TotalRecords] int NOT NULL,
        [ValidRecords] int NOT NULL,
        [ErrorRecords] int NOT NULL,
        [CreatedByUserId] nvarchar(max) NOT NULL,
        [AppliedAtUtc] datetime2 NULL,
        [Message] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ImportBatches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [ImportStagedRows] (
        [Id] uniqueidentifier NOT NULL,
        [BatchId] uniqueidentifier NOT NULL,
        [RowNumber] int NOT NULL,
        [DataJson] nvarchar(max) NOT NULL,
        [IsValid] bit NOT NULL,
        [Error] nvarchar(1000) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ImportStagedRows] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [Languages] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [NativeName] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Languages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [PaymentTerms] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(24) NOT NULL,
        [Name] nvarchar(120) NOT NULL,
        [Days] int NULL,
        [Kind] nvarchar(20) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PaymentTerms] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [PostalOffices] (
        [Id] uniqueidentifier NOT NULL,
        [PinCode] nvarchar(6) NOT NULL,
        [OfficeName] nvarchar(200) NOT NULL,
        [OfficeType] nvarchar(50) NOT NULL,
        [DeliveryStatus] nvarchar(30) NOT NULL,
        [CircleName] nvarchar(150) NOT NULL,
        [RegionName] nvarchar(150) NOT NULL,
        [DivisionName] nvarchar(150) NOT NULL,
        [DistrictName] nvarchar(150) NOT NULL,
        [StateName] nvarchar(150) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_PostalOffices] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [ReferenceDatasets] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(160) NOT NULL,
        [OwnershipLevel] nvarchar(20) NOT NULL,
        [SourceName] nvarchar(max) NOT NULL,
        [SourceUrl] nvarchar(max) NOT NULL,
        [License] nvarchar(200) NOT NULL,
        [RefreshCadence] nvarchar(max) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [RecordCount] int NOT NULL,
        [LastImportedAtUtc] datetime2 NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ReferenceDatasets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [ReferenceDataVersions] (
        [Id] uniqueidentifier NOT NULL,
        [DatasetCode] nvarchar(40) NOT NULL,
        [Version] int NOT NULL,
        [SourceVersion] nvarchar(80) NOT NULL,
        [SourceHash] nvarchar(64) NOT NULL,
        [RecordCount] int NOT NULL,
        [ImportedAtUtc] datetime2 NOT NULL,
        [ImportedBy] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_ReferenceDataVersions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [SubDistricts] (
        [Id] uniqueidentifier NOT NULL,
        [DistrictId] uniqueidentifier NOT NULL,
        [LgdCode] nvarchar(30) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [NameLocal] nvarchar(max) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SubDistricts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [TaxTypes] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(30) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Kind] nvarchar(20) NOT NULL,
        [CountryCode] nvarchar(2) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TaxTypes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [TimeZones] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(60) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TimeZones] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [UnitConversions] (
        [Id] uniqueidentifier NOT NULL,
        [ProductId] uniqueidentifier NULL,
        [FromUnitCode] nvarchar(16) NOT NULL,
        [ToUnitCode] nvarchar(16) NOT NULL,
        [Factor] decimal(18,4) NOT NULL,
        [EffectiveFrom] datetime2 NULL,
        [EffectiveTo] datetime2 NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_UnitConversions] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE TABLE [Villages] (
        [Id] uniqueidentifier NOT NULL,
        [SubDistrictId] uniqueidentifier NOT NULL,
        [LgdCode] nvarchar(30) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [NameLocal] nvarchar(max) NOT NULL,
        [PinCode] nvarchar(6) NOT NULL,
        [IsActive] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_Villages] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Districts_LgdCode] ON [Districts] ([LgdCode]) WHERE [LgdCode] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_Districts_StateRegionId_Name] ON [Districts] ([StateRegionId], [Name]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_GstNotifications_NotificationNumber] ON [GstNotifications] ([NotificationNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HsnSacCodes_Kind_Code] ON [HsnSacCodes] ([Kind], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_HsnSacCodes_Kind_ParentCode] ON [HsnSacCodes] ([Kind], [ParentCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_ImportBatches_DatasetCode_CreatedAtUtc] ON [ImportBatches] ([DatasetCode], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_ImportStagedRows_BatchId] ON [ImportStagedRows] ([BatchId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Languages_Code] ON [Languages] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PaymentTerms_Code] ON [PaymentTerms] ([Code]) WHERE [TenantKey] IS NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_PaymentTerms_TenantKey_Code] ON [PaymentTerms] ([TenantKey], [Code]) WHERE [TenantKey] IS NOT NULL AND [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_PostalOffices_DistrictName_StateName] ON [PostalOffices] ([DistrictName], [StateName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_PostalOffices_PinCode] ON [PostalOffices] ([PinCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReferenceDatasets_Code] ON [ReferenceDatasets] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ReferenceDataVersions_DatasetCode_Version] ON [ReferenceDataVersions] ([DatasetCode], [Version]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_SubDistricts_DistrictId] ON [SubDistricts] ([DistrictId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SubDistricts_LgdCode] ON [SubDistricts] ([LgdCode]) WHERE [LgdCode] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TaxTypes_CountryCode_Code] ON [TaxTypes] ([CountryCode], [Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TimeZones_Code] ON [TimeZones] ([Code]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_UnitConversions_TenantKey_ProductId_FromUnitCode_ToUnitCode] ON [UnitConversions] ([TenantKey], [ProductId], [FromUnitCode], [ToUnitCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Villages_LgdCode] ON [Villages] ([LgdCode]) WHERE [LgdCode] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_Villages_PinCode] ON [Villages] ([PinCode]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    CREATE INDEX [IX_Villages_SubDistrictId] ON [Villages] ([SubDistrictId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209051245_AddIndiaReferencePackage'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209051245_AddIndiaReferencePackage', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [CustomerVisits] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NOT NULL,
        [ClientId] uniqueidentifier NOT NULL,
        [RouteId] uniqueidentifier NULL,
        [RouteStopId] uniqueidentifier NULL,
        [PlannedAt] datetime2 NOT NULL,
        [CheckedInAt] datetime2 NULL,
        [CheckedOutAt] datetime2 NULL,
        [CheckInLat] nvarchar(max) NOT NULL,
        [CheckInLng] nvarchar(max) NOT NULL,
        [CheckOutLat] nvarchar(max) NOT NULL,
        [CheckOutLng] nvarchar(max) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [Outcome] nvarchar(max) NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_CustomerVisits] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [MobileSyncOperations] (
        [Id] uniqueidentifier NOT NULL,
        [OperationId] nvarchar(120) NOT NULL,
        [DeviceId] nvarchar(120) NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        [EntityType] nvarchar(40) NOT NULL,
        [EntityId] nvarchar(120) NOT NULL,
        [OperationType] nvarchar(20) NOT NULL,
        [ClientTimestamp] datetime2 NOT NULL,
        [PayloadJson] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Error] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_MobileSyncOperations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesLeads] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NULL,
        [BusinessName] nvarchar(max) NOT NULL,
        [ContactName] nvarchar(max) NOT NULL,
        [Phone] nvarchar(max) NOT NULL,
        [Email] nvarchar(max) NOT NULL,
        [Gstin] nvarchar(15) NOT NULL,
        [Address] nvarchar(max) NOT NULL,
        [City] nvarchar(max) NOT NULL,
        [State] nvarchar(max) NOT NULL,
        [Pin] nvarchar(max) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [RejectionReason] nvarchar(max) NOT NULL,
        [ApprovedClientId] uniqueidentifier NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesLeads] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesmanAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [EmployeeId] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [SalesmanCode] nvarchar(40) NOT NULL,
        [CompanyId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [ReportingManagerEmployeeId] uniqueidentifier NULL,
        [WarehouseGodownId] uniqueidentifier NULL,
        [Status] nvarchar(20) NOT NULL,
        [EffectiveFrom] datetime2 NOT NULL,
        [EffectiveTo] datetime2 NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesmanAssignments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesmanCustomerAssignments] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NOT NULL,
        [ClientId] uniqueidentifier NOT NULL,
        [TerritoryId] uniqueidentifier NULL,
        [RouteId] uniqueidentifier NULL,
        [EffectiveFrom] datetime2 NOT NULL,
        [EffectiveTo] datetime2 NULL,
        [Active] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesmanCustomerAssignments] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesmanDevices] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NULL,
        [UserId] nvarchar(450) NOT NULL,
        [DeviceId] nvarchar(120) NOT NULL,
        [DeviceName] nvarchar(max) NOT NULL,
        [RegisteredAt] datetime2 NOT NULL,
        [LastSyncAt] datetime2 NULL,
        [Revoked] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesmanDevices] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesRoutes] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(160) NOT NULL,
        [TerritoryId] uniqueidentifier NULL,
        [SalesmanAssignmentId] uniqueidentifier NULL,
        [VisitFrequency] nvarchar(20) NOT NULL,
        [WorkingDays] nvarchar(max) NOT NULL,
        [EffectiveFrom] datetime2 NULL,
        [EffectiveTo] datetime2 NULL,
        [Active] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesRoutes] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesTargets] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [TerritoryId] uniqueidentifier NULL,
        [PeriodType] nvarchar(20) NOT NULL,
        [PeriodStart] datetime2 NOT NULL,
        [PeriodEnd] datetime2 NOT NULL,
        [SalesTargetAmount] decimal(18,4) NOT NULL,
        [CollectionTargetAmount] decimal(18,4) NOT NULL,
        [NewCustomerTarget] int NOT NULL,
        [Notes] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesTargets] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesTerritories] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(40) NOT NULL,
        [Name] nvarchar(160) NOT NULL,
        [CompanyId] uniqueidentifier NULL,
        [BranchId] uniqueidentifier NULL,
        [State] nvarchar(max) NOT NULL,
        [District] nvarchar(max) NOT NULL,
        [City] nvarchar(max) NOT NULL,
        [Area] nvarchar(max) NOT NULL,
        [PinCodes] nvarchar(max) NOT NULL,
        [ManagerEmployeeId] uniqueidentifier NULL,
        [Active] bit NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesTerritories] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [TenantSfaConfigurations] (
        [Id] uniqueidentifier NOT NULL,
        [SfaEnabled] bit NOT NULL,
        [GpsCheckInRequired] bit NOT NULL,
        [GpsCheckOutRequired] bit NOT NULL,
        [VisitRadiusMeters] int NOT NULL,
        [AllowOfflineOrders] bit NOT NULL,
        [AllowOfflineCollections] bit NOT NULL,
        [AllowOfflineCustomerCreate] bit NOT NULL,
        [MaxDevicesPerUser] int NOT NULL,
        [AllowedPaymentMethods] nvarchar(max) NOT NULL,
        [OrderWorkflow] nvarchar(max) NOT NULL,
        [CollectionWorkflow] nvarchar(max) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_TenantSfaConfigurations] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE TABLE [SalesRouteStops] (
        [Id] uniqueidentifier NOT NULL,
        [SalesRouteId] uniqueidentifier NOT NULL,
        [ClientId] uniqueidentifier NOT NULL,
        [Sequence] int NOT NULL,
        [VisitWindow] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_SalesRouteStops] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SalesRouteStops_SalesRoutes_SalesRouteId] FOREIGN KEY ([SalesRouteId]) REFERENCES [SalesRoutes] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_CustomerVisits_TenantKey_ClientId_PlannedAt] ON [CustomerVisits] ([TenantKey], [ClientId], [PlannedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_CustomerVisits_TenantKey_SalesmanAssignmentId_PlannedAt] ON [CustomerVisits] ([TenantKey], [SalesmanAssignmentId], [PlannedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_MobileSyncOperations_TenantKey_OperationId] ON [MobileSyncOperations] ([TenantKey], [OperationId]) WHERE [OperationId] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_SalesLeads_TenantKey_Status_CreatedAtUtc] ON [SalesLeads] ([TenantKey], [Status], [CreatedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_SalesmanAssignments_TenantKey_EmployeeId_EffectiveFrom] ON [SalesmanAssignments] ([TenantKey], [EmployeeId], [EffectiveFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_SalesmanCustomerAssignments_TenantKey_SalesmanAssignmentId_ClientId_EffectiveFrom] ON [SalesmanCustomerAssignments] ([TenantKey], [SalesmanAssignmentId], [ClientId], [EffectiveFrom]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SalesmanDevices_TenantKey_DeviceId] ON [SalesmanDevices] ([TenantKey], [DeviceId]) WHERE [DeviceId] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SalesRoutes_TenantKey_Code] ON [SalesRoutes] ([TenantKey], [Code]) WHERE [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_SalesRouteStops_SalesRouteId_ClientId_Sequence] ON [SalesRouteStops] ([SalesRouteId], [ClientId], [Sequence]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    CREATE INDEX [IX_SalesTargets_TenantKey_SalesmanAssignmentId_PeriodStart_PeriodType] ON [SalesTargets] ([TenantKey], [SalesmanAssignmentId], [PeriodStart], [PeriodType]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_SalesTerritories_TenantKey_Code] ON [SalesTerritories] ([TenantKey], [Code]) WHERE [Code] <> ''''');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_TenantSfaConfigurations_TenantKey] ON [TenantSfaConfigurations] ([TenantKey]) WHERE [TenantKey] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209071935_AddSfaFoundation'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209071935_AddSfaFoundation', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105825_AddClientGeoCredit'
)
BEGIN
    ALTER TABLE [Clients] ADD [CreditLimit] decimal(18,4) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105825_AddClientGeoCredit'
)
BEGIN
    ALTER TABLE [Clients] ADD [Latitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105825_AddClientGeoCredit'
)
BEGIN
    ALTER TABLE [Clients] ADD [Longitude] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209105825_AddClientGeoCredit'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209105825_AddClientGeoCredit', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209122929_AddSfaAttendancePunch'
)
BEGIN
    CREATE TABLE [SalesmanAttendancePunches] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NOT NULL,
        [Day] datetime2 NOT NULL,
        [StartAt] datetime2 NULL,
        [EndAt] datetime2 NULL,
        [StartLat] nvarchar(50) NOT NULL,
        [StartLng] nvarchar(50) NOT NULL,
        [EndLat] nvarchar(50) NOT NULL,
        [EndLng] nvarchar(50) NOT NULL,
        [Note] nvarchar(500) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesmanAttendancePunches] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209122929_AddSfaAttendancePunch'
)
BEGIN
    CREATE INDEX [IX_SalesmanAttendancePunches_TenantKey_SalesmanAssignmentId_Day] ON [SalesmanAttendancePunches] ([TenantKey], [SalesmanAssignmentId], [Day]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209122929_AddSfaAttendancePunch'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209122929_AddSfaAttendancePunch', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209125551_AddSfaIssues'
)
BEGIN
    CREATE TABLE [SalesIssues] (
        [Id] uniqueidentifier NOT NULL,
        [SalesmanAssignmentId] uniqueidentifier NULL,
        [ClientId] uniqueidentifier NULL,
        [Type] nvarchar(40) NOT NULL,
        [Subject] nvarchar(200) NOT NULL,
        [Details] nvarchar(max) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [TenantKey] nvarchar(100) NULL,
        [CreatedAtUtc] datetime2 NOT NULL,
        [UpdatedAtUtc] datetime2 NOT NULL,
        [RowVersion] rowversion NOT NULL,
        CONSTRAINT [PK_SalesIssues] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209125551_AddSfaIssues'
)
BEGIN
    CREATE INDEX [IX_SalesIssues_TenantKey_SalesmanAssignmentId_Status] ON [SalesIssues] ([TenantKey], [SalesmanAssignmentId], [Status]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261209125551_AddSfaIssues'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261209125551_AddSfaIssues', N'10.0.16');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [DeliveryPersons] ADD [EmployeeId] uniqueidentifier NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [DeliveryPersons] ADD [VehicleNo] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [AssignedAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [ClientPhone] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveredAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveryAddress] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveryLat] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [DeliveryLng] float NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [FailureReason] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [OtpAttempts] int NOT NULL DEFAULT 0;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [OtpExpiresAtUtc] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [OtpHash] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [OtpVerified] bit NOT NULL DEFAULT CAST(0 AS bit);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [PaymentMode] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [PickedUpAt] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [ProofNote] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [ProofPhotoPath] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [RecipientName] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    ALTER TABLE [Deliveries] ADD [SignaturePath] nvarchar(max) NOT NULL DEFAULT N'';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261210074230_AddDeliveryDriverFields'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261210074230_AddDeliveryDriverFields', N'10.0.16');
END;

COMMIT;
GO

