using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class PurchaseOrder : BaseEntity
{
    public string PurchaseOrderNumber { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime? ExpectedDate { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierAddress { get; set; } = string.Empty;
    public string SupplierGstin { get; set; } = string.Empty;
    public string Status { get; set; } = "open"; // open | received | billed | paid | cancelled
    public bool ApplyRoundOff { get; set; }
    public bool PricesIncludeTax { get; set; }
    public bool Interstate { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal TotalTax { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal RoundOff { get; set; }
    public string Note { get; set; } = string.Empty;
    public Guid? PurchaseId { get; set; }
    public List<PurchaseOrderItem> Items { get; set; } = new();
}

public sealed class PurchaseOrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseOrderId { get; set; }
    public Guid? ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Hsn { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal ReceivedQuantity { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal CessPercent { get; set; }
}
