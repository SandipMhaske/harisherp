using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Template : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public bool IsDefault { get; set; }
}

public sealed class StockMove : BaseEntity
{
    public Guid ProductId { get; set; }
    public Guid? BranchId { get; set; }
    public string Type { get; set; } = "adjustment"; // transfer | adjustment
    public Guid? FromGodown { get; set; }
    public Guid? ToGodown { get; set; }
    public Guid? Godown { get; set; }
    public decimal Delta { get; set; }
    public decimal Qty { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public decimal UnitCost { get; set; }
    public decimal TotalCost { get; set; }
}

public sealed class ProductBatch : BaseEntity
{
    public Guid ProductId { get; set; }
    public string BatchNumber { get; set; } = string.Empty;
    public DateTime? ManufacturingDate { get; set; }
    public DateTime? ExpiryDate { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierGstin { get; set; } = string.Empty;
    public string PurchaseId { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal AvailableQty { get; set; }
    public decimal ReturnedQty { get; set; }
    public decimal WrittenOffQty { get; set; }
    public decimal PurchaseRate { get; set; }
    public decimal Mrp { get; set; }
    public decimal SellingPrice { get; set; }
    public bool Blocked { get; set; }
    public bool Quarantined { get; set; }
    public string Status { get; set; } = string.Empty;
    public string SerialNumbersJson { get; set; } = "";
}