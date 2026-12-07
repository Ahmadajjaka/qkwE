using MAMO.Core.Enums;

namespace MAMO.Core.Entities;

public sealed class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class UnitOfMeasure
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public required string Symbol { get; set; }
    public bool SupportsFractionalQuantity { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class Product
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string InternalCode { get; set; }
    public string? Barcode { get; set; }
    public required string Name { get; set; }
    public Guid CategoryId { get; set; }
    public Guid BaseUnitId { get; set; }
    public decimal LastPurchaseCost { get; set; }
    public decimal WeightedAverageCost { get; set; }
    public decimal SalePrice { get; set; }
    public decimal StockQuantity { get; set; }
    public decimal ReorderThreshold { get; set; }
    public string? ImagePath { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Category Category { get; set; } = null!;
    public UnitOfMeasure BaseUnit { get; set; } = null!;
    public ICollection<ProductUnitConversion> UnitConversions { get; set; } = new List<ProductUnitConversion>();
}

public sealed class ProductUnitConversion
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProductId { get; set; }
    public Guid UnitId { get; set; }
    public decimal ConversionFactorToBase { get; set; }
    public decimal? OverrideSalePrice { get; set; }
    public string? UnitBarcode { get; set; }

    public Product Product { get; set; } = null!;
    public UnitOfMeasure Unit { get; set; } = null!;
}

public sealed class Customer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal CurrentDebtBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class Supplier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal CurrentDebtBalance { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class SalesInvoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string InvoiceNumber { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Posted;
    public decimal SubTotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal NetTotal { get; set; }
    public decimal TotalCogs { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string? SourceOperationId { get; set; }
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;

    public Customer? Customer { get; set; }
    public ICollection<SalesInvoiceItem> Items { get; set; } = new List<SalesInvoiceItem>();
}

public sealed class SalesInvoiceItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesInvoiceId { get; set; }
    public Guid ProductId { get; set; }
    public Guid UnitId { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantityDeducted { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal HistoricalUnitCost { get; set; }
    public decimal LineTotal { get; set; }
    public decimal LineCogs { get; set; }

    public SalesInvoice SalesInvoice { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public sealed class PurchaseInvoice
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string InvoiceNumber { get; set; }
    public Guid SupplierId { get; set; }
    public Guid CreatedByUserId { get; set; }
    public PaymentMethod PaymentMethod { get; set; }
    public InvoiceStatus Status { get; set; } = InvoiceStatus.Posted;
    public decimal NetTotal { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public DateTime IssuedAtUtc { get; set; } = DateTime.UtcNow;

    public Supplier Supplier { get; set; } = null!;
    public ICollection<PurchaseInvoiceItem> Items { get; set; } = new List<PurchaseInvoiceItem>();
}

public sealed class PurchaseInvoiceItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseInvoiceId { get; set; }
    public Guid ProductId { get; set; }
    public Guid UnitId { get; set; }
    public decimal Quantity { get; set; }
    public decimal BaseQuantityAdded { get; set; }
    public decimal UnitCost { get; set; }
    public decimal LineTotal { get; set; }

    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public Product Product { get; set; } = null!;
}

public sealed class CashboxShift
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid OpenedByUserId { get; set; }
    public decimal OpeningBalance { get; set; }
    public decimal? ActualCountedBalance { get; set; }
    public decimal? ExpectedBalanceAtClose { get; set; }
    public bool IsOpen { get; set; } = true;
    public DateTime OpenedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ClosedAtUtc { get; set; }
}

public sealed class CashboxTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ShiftId { get; set; }
    public CashboxTransactionType TransactionType { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    public CashboxShift Shift { get; set; } = null!;
}

public sealed class Expense
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Category { get; set; }
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public string? AttachmentPath { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime ExpenseDateUtc { get; set; } = DateTime.UtcNow;
}

public sealed class OwnerWithdrawal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public decimal Amount { get; set; }
    public string? Notes { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTime WithdrawnAtUtc { get; set; } = DateTime.UtcNow;
}

public sealed class AppSetting
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
