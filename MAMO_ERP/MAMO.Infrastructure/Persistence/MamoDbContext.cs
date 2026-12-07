using MAMO.Core.Entities;
using Microsoft.EntityFrameworkCore;

namespace MAMO.Infrastructure.Persistence;

public sealed class MamoDbContext : DbContext
{
    public MamoDbContext(DbContextOptions<MamoDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<ConnectedDevice> ConnectedDevices => Set<ConnectedDevice>();
    public DbSet<DevicePairingToken> DevicePairingTokens => Set<DevicePairingToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ProcessedOperation> ProcessedOperations => Set<ProcessedOperation>();

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductUnitConversion> ProductUnitConversions => Set<ProductUnitConversion>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SalesInvoice> SalesInvoices => Set<SalesInvoice>();
    public DbSet<SalesInvoiceItem> SalesInvoiceItems => Set<SalesInvoiceItem>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseInvoiceItem> PurchaseInvoiceItems => Set<PurchaseInvoiceItem>();
    public DbSet<CashboxShift> CashboxShifts => Set<CashboxShift>();
    public DbSet<CashboxTransaction> CashboxTransactions => Set<CashboxTransaction>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<OwnerWithdrawal> OwnerWithdrawals => Set<OwnerWithdrawal>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Username).IsUnique();
            e.Property(u => u.Username).HasMaxLength(64);
            e.Property(u => u.DisplayName).HasMaxLength(120);
        });

        modelBuilder.Entity<RolePermission>(e =>
        {
            e.HasIndex(p => new { p.UserId, p.Module }).IsUnique();
            e.HasOne(p => p.User)
                .WithMany(u => u.Permissions)
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConnectedDevice>(e =>
        {
            e.HasIndex(d => d.DeviceIdentifier).IsUnique();
            e.HasOne(d => d.AssignedUser)
                .WithMany()
                .HasForeignKey(d => d.AssignedUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DevicePairingToken>(e =>
        {
            e.HasIndex(t => t.TokenHash).IsUnique();
        });

        modelBuilder.Entity<ProcessedOperation>(e =>
        {
            e.HasIndex(o => o.OperationId).IsUnique();
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(c => c.Name).IsUnique();
        });

        modelBuilder.Entity<UnitOfMeasure>(e =>
        {
            e.HasIndex(u => u.Name).IsUnique();
        });

        modelBuilder.Entity<Product>(e =>
        {
            e.HasIndex(p => p.InternalCode).IsUnique();
            e.HasIndex(p => p.Barcode);
            e.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(p => p.BaseUnit).WithMany().HasForeignKey(p => p.BaseUnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductUnitConversion>(e =>
        {
            e.HasIndex(c => new { c.ProductId, c.UnitId }).IsUnique();
            e.HasOne(c => c.Product).WithMany(p => p.UnitConversions).HasForeignKey(c => c.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.Unit).WithMany().HasForeignKey(c => c.UnitId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesInvoice>(e =>
        {
            e.HasIndex(s => s.InvoiceNumber).IsUnique();
            e.HasIndex(s => s.SourceOperationId);
            e.HasOne(s => s.Customer).WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SalesInvoiceItem>(e =>
        {
            e.HasOne(i => i.SalesInvoice).WithMany(s => s.Items).HasForeignKey(i => i.SalesInvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseInvoice>(e =>
        {
            e.HasIndex(p => p.InvoiceNumber).IsUnique();
            e.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<PurchaseInvoiceItem>(e =>
        {
            e.HasOne(i => i.PurchaseInvoice).WithMany(p => p.Items).HasForeignKey(i => i.PurchaseInvoiceId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(i => i.Product).WithMany().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CashboxTransaction>(e =>
        {
            e.HasOne(t => t.Shift).WithMany().HasForeignKey(t => t.ShiftId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AppSetting>(e =>
        {
            e.HasKey(s => s.Key);
        });
    }
}
