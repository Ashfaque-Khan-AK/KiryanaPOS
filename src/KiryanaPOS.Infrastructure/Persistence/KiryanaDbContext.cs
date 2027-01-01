using System.Reflection;
using KiryanaPOS.Domain.Catalog;
using KiryanaPOS.Domain.Common;
using KiryanaPOS.Domain.Core;
using KiryanaPOS.Domain.Finance;
using KiryanaPOS.Domain.Inventory;
using KiryanaPOS.Domain.Parties;
using KiryanaPOS.Domain.Purchasing;
using KiryanaPOS.Domain.Sales;
using KiryanaPOS.Domain.SystemManagement;
using Microsoft.EntityFrameworkCore;

namespace KiryanaPOS.Infrastructure.Persistence;

/// <summary>
/// The single write boundary for the local POS database. All inventory and financial
/// mutations must be committed through a database transaction in this context.
/// </summary>
public sealed class KiryanaDbContext : DbContext
{
    private static readonly MethodInfo AuditForeignKeyMethod = typeof(KiryanaDbContext)
        .GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
        .Single(method => method.Name == nameof(ConfigureAuditForeignKeys) && method.IsGenericMethodDefinition);

    /// <summary>Financial and ledger records that may never be physically deleted through EF.</summary>
    private static readonly HashSet<Type> DeleteProtectedTypes =
    [
        typeof(Sale), typeof(SaleItem), typeof(SaleReturn), typeof(SaleReturnItem),
        typeof(Purchase), typeof(PurchaseItem), typeof(PurchaseReturn), typeof(PurchaseReturnItem),
        typeof(Payment), typeof(StockMovement), typeof(JournalEntry), typeof(JournalLine),
        typeof(CustomerLedgerEntry), typeof(SupplierLedgerEntry), typeof(CashTransaction), typeof(AuditLog)
    ];

    public KiryanaDbContext(DbContextOptions<KiryanaDbContext> options)
        : base(options)
    {
    }

    /// <summary>Authenticated API actor for this request; null for internal jobs and tests.</summary>
    public Guid? CurrentUserId { get; set; }

    /// <summary>Validated device context from the local API request, when supplied.</summary>
    public Guid? CurrentDeviceRegistrationId { get; set; }

    public Guid? CurrentCorrelationId { get; set; }

    public string? CurrentHttpMethod { get; set; }

    public string? CurrentPath { get; set; }

    public string? CurrentIpAddress { get; set; }

    // Core
    public DbSet<Store> Stores => Set<Store>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<LocalizedResource> LocalizedResources => Set<LocalizedResource>();
    public DbSet<ReceiptTemplate> ReceiptTemplates => Set<ReceiptTemplate>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<UserPermissionOverride> UserPermissionOverrides => Set<UserPermissionOverride>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    // Catalog
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductTranslation> ProductTranslations => Set<ProductTranslation>();
    public DbSet<ProductUnit> ProductUnits => Set<ProductUnit>();
    public DbSet<ProductBarcode> ProductBarcodes => Set<ProductBarcode>();
    public DbSet<ProductPrice> ProductPrices => Set<ProductPrice>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductBatch> ProductBatches => Set<ProductBatch>();

    // Inventory
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<StockAdjustment> StockAdjustments => Set<StockAdjustment>();
    public DbSet<StockAdjustmentItem> StockAdjustmentItems => Set<StockAdjustmentItem>();
    public DbSet<StockCount> StockCounts => Set<StockCount>();
    public DbSet<StockCountItem> StockCountItems => Set<StockCountItem>();
    public DbSet<StockTransfer> StockTransfers => Set<StockTransfer>();
    public DbSet<StockTransferItem> StockTransferItems => Set<StockTransferItem>();

    // Sales
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<SaleReturnItem> SaleReturnItems => Set<SaleReturnItem>();
    public DbSet<HeldSale> HeldSales => Set<HeldSale>();
    public DbSet<HeldSaleItem> HeldSaleItems => Set<HeldSaleItem>();

    // Purchasing
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<PurchaseReturn> PurchaseReturns => Set<PurchaseReturn>();
    public DbSet<PurchaseReturnItem> PurchaseReturnItems => Set<PurchaseReturnItem>();

    // Parties
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerLedgerEntry> CustomerLedgerEntries => Set<CustomerLedgerEntry>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierLedgerEntry> SupplierLedgerEntries => Set<SupplierLedgerEntry>();

    // Finance
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<FiscalPeriod> FiscalPeriods => Set<FiscalPeriod>();
    public DbSet<PaymentMethod> PaymentMethods => Set<PaymentMethod>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<CashRegister> CashRegisters => Set<CashRegister>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashTransaction> CashTransactions => Set<CashTransaction>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();
    public DbSet<JournalLine> JournalLines => Set<JournalLine>();

    // System
    public DbSet<NotificationLog> NotificationLogs => Set<NotificationLog>();
    public DbSet<BackupHistory> BackupHistories => Set<BackupHistory>();
    public DbSet<SyncQueue> SyncQueue => Set<SyncQueue>();
    public DbSet<SyncHistory> SyncHistories => Set<SyncHistory>();
    public DbSet<SyncConflict> SyncConflicts => Set<SyncConflict>();
    public DbSet<DeviceRegistration> DeviceRegistrations => Set<DeviceRegistration>();
    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every string is explicitly sized in the module configurations, except a few
        // bounded audit/diagnostic fields. This cap prevents accidental unbounded text columns.
        configurationBuilder.Properties<string>().HaveMaxLength(512);

        // All DateTimeOffset columns are INTEGER UTC ticks, which SQLite can sort and range-index.
        configurationBuilder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        CoreConfiguration.Configure(modelBuilder);
        CatalogConfiguration.Configure(modelBuilder);
        InventoryConfiguration.Configure(modelBuilder);
        SalesConfiguration.Configure(modelBuilder);
        PurchasingConfiguration.Configure(modelBuilder);
        PartiesConfiguration.Configure(modelBuilder);
        FinanceConfiguration.Configure(modelBuilder);
        SystemConfiguration.Configure(modelBuilder);

        ApplyGlobalConventions(modelBuilder);
        ConfigureAuditForeignKeys(modelBuilder);

        base.OnModelCreating(modelBuilder);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareTrackedChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareTrackedChanges();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void PrepareTrackedChanges()
    {
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State == EntityState.Deleted && DeleteProtectedTypes.Contains(entry.Entity.GetType()))
            {
                throw new InvalidOperationException(
                    $"Physical deletion of {entry.Entity.GetType().Name} is prohibited. Use a reversal or status change instead.");
            }
        }

        foreach (var entry in ChangeTracker.Entries<AuditableEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.RowVersion <= 0)
                {
                    entry.Entity.RowVersion = 1;
                }

                if (entry.Entity.CreatedAtUtc == default)
                {
                    entry.Entity.CreatedAtUtc = now;
                }
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.RowVersion = checked(entry.Entity.RowVersion + 1);
            }
        }

        foreach (var entry in ChangeTracker.Entries<StockBalance>())
        {
            if (entry.State == EntityState.Added && entry.Entity.RowVersion <= 0)
            {
                entry.Entity.RowVersion = 1;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.RowVersion = checked(entry.Entity.RowVersion + 1);
            }
        }

        foreach (var entry in ChangeTracker.Entries<UserSession>())
        {
            if (entry.State == EntityState.Added && entry.Entity.RowVersion <= 0)
            {
                entry.Entity.RowVersion = 1;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.RowVersion = checked(entry.Entity.RowVersion + 1);
            }
        }
    }

    private static void ApplyGlobalConventions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var idProperty = entityType.FindProperty("Id");
            if (idProperty is not null)
            {
                idProperty.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
            }

            var rowVersion = entityType.FindProperty("RowVersion");
            if (rowVersion is not null)
            {
                rowVersion.IsConcurrencyToken = true;
            }

            var tableName = entityType.GetTableName();
            if (tableName is not null && entityType.FindPrimaryKey() is null && entityType.BaseType is null)
            {
                throw new InvalidOperationException($"Entity {entityType.ClrType.Name} must define a primary key explicitly.");
            }
        }
    }

    private static void ConfigureAuditForeignKeys(ModelBuilder modelBuilder)
    {
        // Only AuditableEntity-derived records receive the three automatic actor FKs.
        // Immutable ledgers (stock movements and party/general ledgers) configure CreatedByUserId manually.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes().ToList())
        {
            if (entityType.BaseType is not null)
            {
                continue;
            }

            if (typeof(AuditableEntity).IsAssignableFrom(entityType.ClrType))
            {
                AuditForeignKeyMethod.MakeGenericMethod(entityType.ClrType).Invoke(null, [modelBuilder]);
            }
        }
    }

    private static void ConfigureAuditForeignKeys<T>(ModelBuilder modelBuilder)
        where T : AuditableEntity
    {
        var builder = modelBuilder.Entity<T>();

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(x => x.UpdatedByUserId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        if (typeof(SoftDeletableEntity).IsAssignableFrom(typeof(T)))
        {
            builder.HasOne<User>()
                .WithMany()
                .HasForeignKey("DeletedByUserId")
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        }
    }
}
