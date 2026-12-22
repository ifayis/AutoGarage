
using AutoGarage.Domain.Entities;
using AutoGarage.Infrastructure.Data.Configurations;
using AutoGarage.Infrastructure.Data.Seeds;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Data;

public sealed class AutoGarageDbContext : DbContext
{
    public AutoGarageDbContext(
        DbContextOptions<AutoGarageDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<SaleItemCostAllocation> SaleItemCostAllocations => Set<SaleItemCostAllocation>();
    public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();
    public DbSet<ProductLocation> ProductLocations => Set<ProductLocation>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StoreRoom> StoreRooms => Set<StoreRoom>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();
    public DbSet<BackupScheduledRun> BackupScheduledRuns => Set<BackupScheduledRun>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<InvoiceSettings> InvoiceSettings => Set<InvoiceSettings>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<VatSettings> VatSettings => Set<VatSettings>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<PurchasePayment> PurchasePayments => Set<PurchasePayment>();
    public DbSet<StoreRoomLocation> StoreRoomLocations => Set<StoreRoomLocation>();
    public DbSet<SaleInvoiceSnapshot> SaleInvoiceSnapshots => Set<SaleInvoiceSnapshot>();
    public DbSet<SaleInvoiceItemSnapshot> SaleInvoiceItemSnapshots => Set<SaleInvoiceItemSnapshot>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<VehicleVisit> VehicleVisits => Set<VehicleVisit>();
    public DbSet<BackupSettings> BackupSettings => Set<BackupSettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Backup and Restore

        modelBuilder.ApplyConfiguration(
            new BackupHistoryConfiguration());

        modelBuilder.ApplyConfiguration(
            new BackupSettingsConfiguration());

        modelBuilder.ApplyConfiguration(
            new BackupScheduledRunConfiguration());

        // Vehicle Management

        modelBuilder.ApplyConfiguration(
            new VehicleConfiguration());

        modelBuilder.ApplyConfiguration(
            new VehicleVisitConfiguration());

        // Vehicle Management
        modelBuilder.ApplyConfiguration(
            new VehicleConfiguration());
        modelBuilder.ApplyConfiguration(
            new VehicleVisitConfiguration());

        // Categories
        modelBuilder.Entity<Category>(e =>
        {
            e.ToTable("Categories", "dbo");
            e.HasKey(x => x.CategoryId).HasName("PK_Categories");
            e.Property(x => x.CategoryId).ValueGeneratedNever();
            e.Property(x => x.CategoryName)
                .HasMaxLength(150)
                .IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => x.CategoryName)
                .IsUnique()
                .HasDatabaseName("UQ_Categories_CategoryName");
        });


        // Store rooms
        modelBuilder.Entity<StoreRoom>(e =>
        {
            e.HasKey(x => x.StoreRoomId);

            e.Property(x => x.RoomName)
                .HasMaxLength(150)
                .IsRequired();

            e.HasIndex(x => x.RoomName)
                .IsUnique()
                .HasDatabaseName("UQ_StoreRooms_RoomName");

            e.HasMany(x => x.Locations)
                .WithOne(x => x.StoreRoom)
                .HasForeignKey(x => x.StoreRoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Store room locations
        modelBuilder.Entity<StoreRoomLocation>(e =>
        {
            e.HasKey(x => x.StoreRoomLocationId);

            e.Property(x => x.LocationCode)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.RackNumber)
                .HasMaxLength(50);

            e.Property(x => x.ShelfNumber)
                .HasMaxLength(50);

            e.Property(x => x.BinNumber)
                .HasMaxLength(50);

            e.Property(x => x.LocationNotes)
                .HasMaxLength(1000);

            e.Property(x => x.IsDeleted)
                .HasDefaultValue(false);

            e.HasIndex(x => new
            {
                x.StoreRoomId,
                x.LocationCode
            })
            .IsUnique();
        });


        // Product locations
        modelBuilder.Entity<ProductLocation>(e =>
        {
            e.HasKey(x => x.ProductLocationId);

            e.HasOne(x => x.Product)
                .WithMany(x => x.ProductLocations)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.StoreRoomLocation)
                .WithMany()
                .HasForeignKey(x => x.StoreRoomLocationId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.ProductId,
                x.StoreRoomLocationId
            })
            .IsUnique();

            e.HasIndex(x => x.ProductId)
                .IsUnique()
                .HasFilter("[IsPrimary] = 1")
                .HasDatabaseName("UQ_ProductLocations_Primary");
        });

        // Products
        modelBuilder.Entity<Product>(e =>
        {
            e.ToTable("Products", "dbo", t =>
            {
                t.HasCheckConstraint(
                    "CK_Products_SellingPrice", "[SellingPrice] >= 0");
                t.HasCheckConstraint(
                    "CK_Products_RestockLevel", "[RestockLevel] >= 0");
                t.HasCheckConstraint(
                    "CK_Products_MinimumStock", "[MinimumStock] >= 0");
            });

            e.HasKey(x => x.ProductId).HasName("PK_Products");
            e.Property(x => x.ProductId).ValueGeneratedNever();
            e.Property(x => x.ProductCode).HasMaxLength(100).IsRequired();
            e.Property(x => x.ProductName).HasMaxLength(250).IsRequired();
            e.Property(x => x.Brand).HasMaxLength(150);
            e.Property(x => x.Unit).HasMaxLength(50).IsRequired();
            e.Property(x => x.SellingPrice).HasPrecision(18, 3);
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => x.ProductCode)
                .IsUnique()
                .HasDatabaseName("UQ_Products_ProductCode");

            e.HasIndex(x => x.Brand)
                .HasDatabaseName("IX_Products_Brand");

            e.HasOne(x => x.Category)
                .WithMany(x => x.Products)
                .HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_Products_Categories");
        });

        // Product barcodes
        modelBuilder.Entity<ProductBarcode>(e =>
        {
            e.ToTable("ProductBarcodes", "dbo");
            e.HasKey(x => x.ProductBarcodeId)
                .HasName("PK_ProductBarcodes");
            e.Property(x => x.ProductBarcodeId).ValueGeneratedOnAdd();
            e.Property(x => x.Barcode).HasMaxLength(150).IsRequired();

            e.HasIndex(x => x.Barcode)
                .IsUnique()
                .HasDatabaseName("UQ_ProductBarcodes_Barcode");

            e.HasOne(x => x.Product)
                .WithMany(x => x.ProductBarcodes)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict)
                .HasConstraintName("FK_ProductBarcodes_Products");
        });

        // Purchases
        modelBuilder.Entity<Purchase>(e =>
        {
            e.HasKey(x => x.PurchaseId);
            e.Property(x => x.PurchaseId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Supplier)
                .WithMany(x => x.Purchases)
                .HasForeignKey(x => x.SupplierId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.PurchaseItems)
                .WithOne(x => x.Purchase)
                .HasForeignKey(x => x.PurchaseId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.PurchaseNumber)
                .HasMaxLength(100)
                .IsRequired();

            e.HasIndex(x => x.PurchaseNumber)
                .IsUnique()
                .HasDatabaseName("UQ_Purchases_PurchaseNumber");

            e.Property(x => x.SubTotal).HasPrecision(18, 3);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 3);
            e.Property(x => x.VATAmount).HasPrecision(18, 3);
            e.Property(x => x.GrandTotal).HasPrecision(18, 3);
        });

        // Purchase items
        modelBuilder.Entity<PurchaseItem>(e =>
        {
            e.HasKey(x => x.PurchaseItemId);
            e.Property(x => x.PurchaseItemId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Purchase)
                .WithMany(x => x.PurchaseItems)
                .HasForeignKey(x => x.PurchaseId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Product)
                .WithMany()
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.InventoryLots)
                .WithOne(x => x.PurchaseItem)
                .HasForeignKey(x => x.PurchaseItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // Quantity is int; retain precision for monetary values.
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
            e.Property(x => x.VATRate).HasPrecision(9, 4);
            e.Property(x => x.VATAmount).HasPrecision(18, 3);
            e.Property(x => x.LineTotal).HasPrecision(18, 3);
        });

        // Inventory lots
        modelBuilder.Entity<InventoryLot>(e =>
        {
            e.HasKey(x => x.InventoryLotId);
            e.Property(x => x.InventoryLotId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Product)
                .WithMany(x => x.InventoryLots)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.PurchaseItem)
                .WithMany(x => x.InventoryLots)
                .HasForeignKey(x => x.PurchaseItemId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.CostAllocations)
                .WithOne(x => x.InventoryLot)
                .HasForeignKey(x => x.InventoryLotId)
                .OnDelete(DeleteBehavior.Restrict);

            // OriginalQuantity and RemainingQuantity are int.
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
        });

        // Sales
        modelBuilder.Entity<Sale>(e =>
        {
            e.HasKey(x => x.SaleId);
            e.Property(x => x.SaleId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.SaleItems)
                .WithOne(x => x.Sale)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.Payments)
                .WithOne(x => x.Sale)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.InvoiceNumber)
                .HasMaxLength(100)
                .IsRequired();

            e.HasIndex(x => x.InvoiceNumber)
                .IsUnique()
                .HasDatabaseName("UQ_Sales_InvoiceNumber");

            e.Property(x => x.SubTotal).HasPrecision(18, 3);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 3);
            e.Property(x => x.LabourCharge).HasPrecision(18, 3);
            e.Property(x => x.VATAmount).HasPrecision(18, 3);
            e.Property(x => x.GrandTotal).HasPrecision(18, 3);
            e.Property(x => x.CostOfGoodsSold).HasPrecision(18, 3);
            e.Property(x => x.GrossProfit).HasPrecision(18, 3);
        });

        // Sale items
        modelBuilder.Entity<SaleItem>(e =>
        {
            e.HasKey(x => x.SaleItemId);
            e.Property(x => x.SaleItemId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Sale)
                .WithMany(x => x.SaleItems)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Product)
                .WithMany(x => x.SaleItems)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany(x => x.CostAllocations)
                .WithOne(x => x.SaleItem)
                .HasForeignKey(x => x.SaleItemId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.UnitSellingPrice).HasPrecision(18, 3);
            e.Property(x => x.DiscountAmount).HasPrecision(18, 3);
            e.Property(x => x.VATRate).HasPrecision(9, 4);
            e.Property(x => x.VATAmount).HasPrecision(18, 3);
            e.Property(x => x.LineTotal).HasPrecision(18, 3);
            e.Property(x => x.CostOfGoodsSold).HasPrecision(18, 3);
            e.Property(x => x.GrossProfit).HasPrecision(18, 3);
        });

        // Sale payments
        modelBuilder.Entity<SalePayment>(e =>
        {
            e.HasKey(x => x.SalePaymentId);
            e.Property(x => x.SalePaymentId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Sale)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.Amount).HasPrecision(18, 3);
        });

        // Stock balances
        modelBuilder.Entity<StockBalance>(e =>
        {
            e.HasKey(x => x.StockBalanceId);
            e.Property(x => x.StockBalanceId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Product)
                .WithMany(x => x.StockBalances)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // QuantityOnHand is int.
            e.HasIndex(x => x.ProductId).IsUnique();
        });

        // Stock movements
        modelBuilder.Entity<StockMovement>(e =>
        {
            e.HasKey(x => x.StockMovementId);
            e.Property(x => x.StockMovementId).ValueGeneratedOnAdd();

            e.HasOne(x => x.Product)
                .WithMany(x => x.StockMovements)
                .HasForeignKey(x => x.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.ReferenceId)
                .HasColumnType("uniqueidentifier");

            e.HasOne(x => x.InventoryLot)
                .WithMany()
                .HasForeignKey(x => x.InventoryLotId)
                .OnDelete(DeleteBehavior.Restrict);

            // QuantityIn and QuantityOut are int.
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
        });

        // Sale item FIFO cost allocations
        modelBuilder.Entity<SaleItemCostAllocation>(e =>
        {
            e.HasKey(x => x.SaleItemCostAllocationId);
            e.Property(x => x.SaleItemCostAllocationId)
                .ValueGeneratedOnAdd();

            e.HasOne(x => x.SaleItem)
                .WithMany(x => x.CostAllocations)
                .HasForeignKey(x => x.SaleItemId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.InventoryLot)
                .WithMany(x => x.CostAllocations)
                .HasForeignKey(x => x.InventoryLotId)
                .OnDelete(DeleteBehavior.Restrict);

            // QuantityAllocated is decimal in the supplied entity.
            e.Property(x => x.QuantityAllocated).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
            e.Property(x => x.TotalCost).HasPrecision(18, 3);
        });

        // Expense categories
        modelBuilder.Entity<ExpenseCategory>(e =>
        {
            e.ToTable("ExpenseCategories", "dbo");

            e.HasKey(x => x.ExpenseCategoryId);

            e.Property(x => x.ExpenseCategoryId)
                .ValueGeneratedOnAdd();

            e.Property(x => x.CategoryName)
                .HasMaxLength(150)
                .IsRequired();

            e.Property(x => x.IsActive)
                .HasDefaultValue(true);

            e.Property(x => x.IsDeleted)
                .HasDefaultValue(false);

            e.HasIndex(x => x.CategoryName)
                .IsUnique()
                .HasDatabaseName(
                    "UQ_ExpenseCategories_CategoryName");

            e.HasMany(x => x.Expenses)
                .WithOne(x => x.ExpenseCategory)
                .HasForeignKey(x => x.ExpenseCategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Expenses
        modelBuilder.Entity<Expense>(e =>
        {
            e.ToTable("Expenses", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_Expenses_Amount",
                    "[Amount] > 0");

                table.HasCheckConstraint(
                    "CK_Expenses_VATRate",
                    "[VATRate] >= 0 AND [VATRate] <= 100");

                table.HasCheckConstraint(
                    "CK_Expenses_VATAmount",
                    "[VATAmount] >= 0");

                table.HasCheckConstraint(
                    "CK_Expenses_RecoverableVATAmount",
                    "[RecoverableVATAmount] >= 0 AND " +
                    "[RecoverableVATAmount] <= [VATAmount]");

                table.HasCheckConstraint(
                    "CK_Expenses_TotalAmount",
                    "[TotalAmount] = [Amount] + [VATAmount]");

                table.HasCheckConstraint(
                    "CK_Expenses_PaymentMethod",
                    "[PaymentMethod] IN " +
                    "('Cash', 'Card', 'Bank Transfer', 'Other')");

                table.HasCheckConstraint(
                    "CK_Expenses_CurrencyCode",
                    "[CurrencyCode] = 'OMR'");
            });

            e.HasKey(x => x.ExpenseId);

            e.Property(x => x.ExpenseId)
                .ValueGeneratedOnAdd();

            e.Property(x => x.Description)
                .HasMaxLength(250)
                .IsRequired();

            e.Property(x => x.CurrencyCode)
                .HasMaxLength(3)
                .IsRequired()
                .HasDefaultValue("OMR");

            e.Property(x => x.Amount)
                .HasPrecision(18, 3);

            e.Property(x => x.VATRate)
                .HasPrecision(5, 2);

            e.Property(x => x.VATAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.RecoverableVATAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.TotalAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.PaymentMethod)
                .HasMaxLength(50)
                .IsRequired();

            e.Property(x => x.ReferenceNumber)
                .HasMaxLength(150);

            e.Property(x => x.Notes)
                .HasMaxLength(1000);

            e.Property(x => x.IsDeleted)
                .HasDefaultValue(false);

            e.HasIndex(x => new
            {
                x.IsDeleted,
                x.ExpenseDate
            })
            .HasDatabaseName(
                "IX_Expenses_IsDeleted_ExpenseDate");

            e.HasIndex(x => new
            {
                x.ExpenseCategoryId,
                x.IsDeleted,
                x.ExpenseDate
            })
            .HasDatabaseName(
                "IX_Expenses_Category_Deleted_Date");
        });

        // Purchase payments
        modelBuilder.Entity<PurchasePayment>(e =>
        {
            e.ToTable("PurchasePayments", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_PurchasePayments_Amount",
                    "[Amount] > 0");

                table.HasCheckConstraint(
                    "CK_PurchasePayments_PaymentMethod",
                    "[PaymentMethod] IN " +
                    "('Cash', 'Card', 'Bank Transfer', 'Other')");
            });

            e.HasKey(x => x.PurchasePaymentId);

            e.Property(x => x.PurchasePaymentId)
                .ValueGeneratedOnAdd();

            e.Property(x => x.Amount)
                .HasPrecision(18, 3);

            e.Property(x => x.PaymentMethod)
                .HasMaxLength(50)
                .IsRequired();

            e.Property(x => x.PaymentReference)
                .HasMaxLength(150);

            e.Property(x => x.Notes)
                .HasMaxLength(1000);

            e.HasOne(x => x.Purchase)
                .WithMany(x => x.Payments)
                .HasForeignKey(x => x.PurchaseId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.PurchaseId,
                x.PaidAt
            })
            .HasDatabaseName(
                "IX_PurchasePayments_PurchaseId_PaidAt");

            e.HasIndex(x => x.PaidAt)
                .HasDatabaseName(
                    "IX_PurchasePayments_PaidAt");
        });

        // Number sequences
        modelBuilder.Entity<NumberSequence>(e =>
        {
            e.ToTable("NumberSequences", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_NumberSequences_CurrentNumber",
                    "[CurrentNumber] >= 0");

                table.HasCheckConstraint(
                    "CK_NumberSequences_NumberLength",
                    "[NumberLength] BETWEEN 1 AND 18");
            });

            e.HasKey(x => x.NumberSequenceId);

            e.Property(x => x.NumberSequenceId)
                .ValueGeneratedNever();

            e.Property(x => x.SequenceName)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.Prefix)
                .HasMaxLength(20)
                .IsRequired();

            e.Property(x => x.CurrentNumber)
                .IsRequired();

            e.Property(x => x.NumberLength)
                .IsRequired();

            e.Property(x => x.IsActive)
                .IsRequired();

            e.HasIndex(x => x.SequenceName)
                .IsUnique()
                .HasDatabaseName(
                    "UQ_NumberSequences_SequenceName");
        });

        // VAT settings
        modelBuilder.Entity<VatSettings>(e =>
        {
            e.ToTable("VatSettings", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_VatSettings_VatRate",
                    "[VatRate] BETWEEN 0 AND 100");

                table.HasCheckConstraint(
                    "CK_VatSettings_EffectivePeriod",
                    "[EffectiveTo] IS NULL OR " +
                    "[EffectiveTo] >= [EffectiveFrom]");
            });

            e.HasKey(x => x.VatSettingsId);

            e.Property(x => x.VatSettingsId)
                .ValueGeneratedNever();

            e.Property(x => x.VatRate)
                .HasPrecision(5, 2)
                .IsRequired();

            e.Property(x => x.IsEnabled)
                .IsRequired();

            e.Property(x => x.EffectiveFrom)
                .HasColumnType("date")
                .IsRequired();

            e.Property(x => x.EffectiveTo)
                .HasColumnType("date");

            e.HasIndex(x => x.EffectiveFrom)
                .IsUnique()
                .HasDatabaseName(
                    "UQ_VatSettings_EffectiveFrom");

            e.HasIndex(x => x.EffectiveTo)
                .IsUnique()
                .HasFilter("[EffectiveTo] IS NULL")
                .HasDatabaseName(
                    "UQ_VatSettings_OpenEndedPeriod");
        });

        // System settings
        modelBuilder.Entity<SystemSetting>(e =>
        {
            e.ToTable("SystemSettings", "dbo");

            e.HasKey(x => x.SystemSettingId);

            e.Property(x => x.SystemSettingId)
                .ValueGeneratedNever();

            e.Property(x => x.SettingKey)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.SettingValue)
                .HasMaxLength(500);

            e.Property(x => x.Description)
                .HasMaxLength(500);

            e.Property(x => x.CreatedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            e.Property(x => x.UpdatedAt)
                .HasColumnType("datetime2")
                .IsRequired();

            e.HasIndex(x => x.SettingKey)
                .IsUnique()
                .HasDatabaseName(
                    "UQ_SystemSettings_SettingKey");
        });

        // Company settings - Invoice bank details
        modelBuilder.Entity<CompanySettings>(e =>
        {
            e.Property(x => x.BankName)
                .HasMaxLength(150);

            e.Property(x => x.BankAccountNumber)
                .HasMaxLength(50);

            e.Property(x => x.BankAccountHolderName)
                .HasMaxLength(250);
        });

        // Invoice settings - Additional display preferences
        modelBuilder.Entity<InvoiceSettings>(e =>
        {
            e.Property(x => x.ShowBankDetails)
                .HasDefaultValue(true)
                .HasSentinel(true)
                .IsRequired();

            e.Property(x => x.ShowAmountInWords)
                .HasDefaultValue(true)
                .HasSentinel(true)
                .IsRequired();

            e.Property(x => x.ShowCustomerBalance)
                .HasDefaultValue(true)
                .HasSentinel(true)
                .IsRequired();
        });

        // Historical sale invoice snapshots
        modelBuilder.Entity<SaleInvoiceSnapshot>(e =>
        {
            e.ToTable("SaleInvoiceSnapshots", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_SaleInvoiceSnapshots_RevisionNumber",
                    "[RevisionNumber] >= 1");

                table.HasCheckConstraint(
                    "CK_SaleInvoiceSnapshots_CurrencyCode",
                    "[CurrencyCode] = 'OMR'");
            });

            e.HasKey(x => x.SaleInvoiceSnapshotId);

            e.Property(x => x.SaleInvoiceSnapshotId)
                .ValueGeneratedNever();

            e.HasOne(x => x.Sale)
                .WithMany()
                .HasForeignKey(x => x.SaleId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => new
            {
                x.SaleId,
                x.RevisionNumber
            })
            .IsUnique()
            .HasDatabaseName(
                "UQ_SaleInvoiceSnapshots_Sale_Revision");

            e.HasIndex(x => x.InvoiceNumber)
                .HasDatabaseName(
                    "IX_SaleInvoiceSnapshots_InvoiceNumber");

            e.Property(x => x.InvoiceNumber)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.CurrencyCode)
                .HasMaxLength(3)
                .IsRequired();

            e.Property(x => x.SaleDate)
                .HasColumnType("datetime2");

            e.Property(x => x.CapturedAtUtc)
                .HasColumnType("datetime2");

            // Company details

            e.Property(x => x.CompanyName)
                .HasMaxLength(250)
                .IsRequired();

            e.Property(x => x.ArabicCompanyName)
                .HasMaxLength(250);

            e.Property(x => x.CompanyPhone1)
                .HasMaxLength(30);

            e.Property(x => x.CompanyPhone2)
                .HasMaxLength(30);

            e.Property(x => x.CompanyEmail)
                .HasMaxLength(250);

            e.Property(x => x.CompanyCRNumber)
                .HasMaxLength(50);

            e.Property(x => x.CompanyVATIN)
                .HasMaxLength(50);

            e.Property(x => x.CompanyPOBox)
                .HasMaxLength(30);

            e.Property(x => x.CompanyPostalCode)
                .HasMaxLength(20);

            e.Property(x => x.CompanyAddressLine1)
                .HasMaxLength(250);

            e.Property(x => x.CompanyAddressLine2)
                .HasMaxLength(250);

            e.Property(x => x.CompanyCity)
                .HasMaxLength(100);

            e.Property(x => x.CompanyCountry)
                .HasMaxLength(150)
                .IsRequired();

            e.Property(x => x.CompanyLogo)
                .HasColumnType("varbinary(max)");

            // Bank details

            e.Property(x => x.BankName)
                .HasMaxLength(150);

            e.Property(x => x.BankAccountNumber)
                .HasMaxLength(50);

            e.Property(x => x.BankAccountHolderName)
                .HasMaxLength(250);

            // Customer details

            e.Property(x => x.CustomerName)
                .IsRequired();

            // Financial details

            e.Property(x => x.SubTotal)
                .HasPrecision(18, 3);

            e.Property(x => x.DiscountAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.LabourCharge)
                .HasPrecision(18, 3);

            e.Property(x => x.VATAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.GrandTotal)
                .HasPrecision(18, 3);

            e.Property(x => x.AmountPaid)
                .HasPrecision(18, 3);

            e.Property(x => x.BalanceDue)
                .HasPrecision(18, 3);

            e.Property(x => x.PreviousBalance)
                .HasPrecision(28, 3);

            e.Property(x => x.CustomerBalance)
                .HasPrecision(28, 3);

            e.Property(x => x.PaymentMethods)
                .HasMaxLength(250);

            // Invoice appearance

            e.Property(x => x.InvoiceTitle)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.PaperSize)
                .HasMaxLength(10)
                .IsRequired();

            e.Property(x => x.CashierName)
                .HasMaxLength(250);

            e.Property(x => x.TermsAndConditions)
                .HasMaxLength(2000);

            e.Property(x => x.FooterText)
                .HasMaxLength(500);

            e.HasMany(x => x.Items)
                .WithOne(x => x.InvoiceSnapshot)
                .HasForeignKey(x => x.SaleInvoiceSnapshotId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        // Historical invoice item snapshots
        modelBuilder.Entity<SaleInvoiceItemSnapshot>(e =>
        {
            e.ToTable("SaleInvoiceItemSnapshots", "dbo", table =>
            {
                table.HasCheckConstraint(
                    "CK_SaleInvoiceItemSnapshots_Quantity",
                    "[Quantity] > 0");

                table.HasCheckConstraint(
                    "CK_SaleInvoiceItemSnapshots_LineNumber",
                    "[LineNumber] >= 1");

                table.HasCheckConstraint(
                    "CK_SaleInvoiceItemSnapshots_VATRate",
                    "[VATRate] BETWEEN 0 AND 100");
            });

            e.HasKey(x => x.SaleInvoiceItemSnapshotId);

            e.Property(x => x.SaleInvoiceItemSnapshotId)
                .ValueGeneratedNever();

            e.HasIndex(x => new
            {
                x.SaleInvoiceSnapshotId,
                x.LineNumber
            })
            .IsUnique()
            .HasDatabaseName(
                "UQ_SaleInvoiceItemSnapshots_LineNumber");

            e.HasIndex(x => new
            {
                x.SaleInvoiceSnapshotId,
                x.SaleItemId
            })
            .IsUnique()
            .HasDatabaseName(
                "UQ_SaleInvoiceItemSnapshots_SaleItem");

            e.Property(x => x.ProductCode)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.ProductName)
                .HasMaxLength(250)
                .IsRequired();

            e.Property(x => x.Brand)
                .HasMaxLength(150);

            e.Property(x => x.Unit)
                .HasMaxLength(50)
                .IsRequired();

            e.Property(x => x.Barcode)
                .HasMaxLength(150);

            e.Property(x => x.StoreLocation)
                .HasMaxLength(500);

            e.Property(x => x.UnitSellingPrice)
                .HasPrecision(18, 3);

            e.Property(x => x.SubTotal)
                .HasPrecision(18, 3);

            e.Property(x => x.DiscountAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.TaxableAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.VATRate)
                .HasPrecision(9, 4);

            e.Property(x => x.VATAmount)
                .HasPrecision(18, 3);

            e.Property(x => x.LineTotal)
                .HasPrecision(18, 3);
        });


        ExpenseCategorySeed.Seed(modelBuilder);
    }
}
