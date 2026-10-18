
using AutoGarage.Domain.Entities;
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
    public DbSet<SaleItemCostAllocation> SaleItemCostAllocations
        => Set<SaleItemCostAllocation>();
    public DbSet<InventoryLot> InventoryLots => Set<InventoryLot>();
    public DbSet<ProductLocation> ProductLocations => Set<ProductLocation>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StoreRoom> StoreRooms => Set<StoreRoom>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<InvoiceSettings> InvoiceSettings => Set<InvoiceSettings>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<VatSettings> VatSettings => Set<VatSettings>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<StoreRoomLocation> StoreRoomLocations => Set<StoreRoomLocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Categories
        modelBuilder.Entity<Category>(e =>
        {
            e.ToTable("Categories", "dbo");
            e.HasKey(x => x.CategoryId).HasName("PK_Categories");
            e.Property(x => x.CategoryId).ValueGeneratedNever();
            e.Property(x => x.CategoryName).HasMaxLength(150).IsRequired();
            e.Property(x => x.IsActive).HasDefaultValue(true);
            e.HasIndex(x => x.CategoryName)
                .IsUnique()
                .HasDatabaseName("UQ_Categories_CategoryName");
        });

        modelBuilder.Entity<StoreRoom>(e =>
        {
            e.HasKey(x => x.StoreRoomId);

            e.Property(x => x.RoomName)
                .HasMaxLength(150)
                .IsRequired();

            e.HasMany(x => x.Locations)
                .WithOne(x => x.StoreRoom)
                .HasForeignKey(x => x.StoreRoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<StoreRoomLocation>(e =>
        {
            e.HasKey(x => x.StoreRoomLocationId);

            e.Property(x => x.LocationCode)
                .HasMaxLength(100)
                .IsRequired();

            e.Property(x => x.RackNumber).HasMaxLength(50);
            e.Property(x => x.ShelfNumber).HasMaxLength(50);
            e.Property(x => x.BinNumber).HasMaxLength(50);

            e.HasIndex(x => new { x.StoreRoomId, x.LocationCode })
                .IsUnique();
        });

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
            e.Property(x => x.PartName).HasMaxLength(250);
            e.Property(x => x.CarCompany).HasMaxLength(150);
            e.Property(x => x.Unit).HasMaxLength(50).IsRequired();
            e.Property(x => x.SellingPrice).HasPrecision(18, 3);
            e.Property(x => x.RestockLevel).HasPrecision(18, 3);
            e.Property(x => x.MinimumStock).HasPrecision(18, 3);
            e.Property(x => x.IsActive).HasDefaultValue(true);

            e.HasIndex(x => x.ProductCode)
                .IsUnique()
                .HasDatabaseName("UQ_Products_ProductCode");

            e.HasIndex(x => x.CarCompany)
                .HasDatabaseName("IX_Products_CarCompany");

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

        // purchase item

        // Purchase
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

            e.Property(x => x.Quantity).HasPrecision(18, 3);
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

            e.Property(x => x.OriginalQuantity).HasPrecision(18, 3);
            e.Property(x => x.RemainingQuantity).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
        });

        // Product locations
        modelBuilder.Entity<ProductLocation>(e =>
        {
            e.HasKey(x => x.ProductLocationId);
            e.Property(x => x.ProductLocationId).ValueGeneratedOnAdd();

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

            e.Property(x => x.Quantity).HasPrecision(18, 3);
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

            e.Property(x => x.QuantityOnHand).HasPrecision(18, 3);

            // One stock balance record per product.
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

            e.HasOne(x => x.InventoryLot)
                .WithMany()
                .HasForeignKey(x => x.InventoryLotId)
                .OnDelete(DeleteBehavior.Restrict);

            e.Property(x => x.QuantityIn).HasPrecision(18, 3);
            e.Property(x => x.QuantityOut).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
        });

        // Cost allocations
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

            e.Property(x => x.QuantityAllocated).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 3);
            e.Property(x => x.TotalCost).HasPrecision(18, 3);
        });

        // SaleItemCostAllocation's inverse navigation
        // is configured above through SaleItem and InventoryLot.
    }
}
