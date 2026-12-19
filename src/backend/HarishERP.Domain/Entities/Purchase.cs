using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Purchase : BaseEntity
{
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    // Optional master link; the string snapshot below is what historical bills print.
    public Guid? SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierAddress { get; set; } = string.Empty;
    public string SupplierGstin { get; set; } = string.Empty;
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal TotalTax { get; set; }
    public decimal TaxableAmount { get; set; }
    public bool ApplyRoundOff { get; set; }
    public decimal RoundOff { get; set; }
    public bool PricesIncludeTax { get; set; }
    public bool Interstate { get; set; }
    public string PaymentStatus { get; set; } = "Unpaid"; // Unpaid | Paid | Partial
    public decimal PaidAmount { get; set; }
    public DateTime? LastPaymentDate { get; set; }
    public string Note { get; set; } = string.Empty;
    public List<PurchaseItem> Items { get; set; } = new();
    public List<PurchasePayment> Payments { get; set; } = new();
}

public sealed class PurchaseItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Hsn { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal CessPercent { get; set; }
}