using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class ProductSerial : BaseEntity
{
    public Guid ProductId { get; set; }
    public Guid? BatchId { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public string Status { get; set; } = "available"; // available|sold|returned|damaged
    public Guid? InvoiceId { get; set; }
    public Guid? PurchaseId { get; set; }
    public DateTime? SoldAtUtc { get; set; }
}

public sealed class PricingScheme : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string SchemeType { get; set; } = "buy-x-get-y"; // buy-x-get-y|discount-percent|flat
    public Guid? ProductId { get; set; }
    public decimal BuyQty { get; set; }
    public decimal FreeQty { get; set; }
    public decimal DiscountPercent { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class InventoryCostLayer : BaseEntity
{
    public Guid ProductId { get; set; }
    public string SourceType { get; set; } = "purchase"; // purchase|manufacturing|return|opening
    public string SourceRef { get; set; } = string.Empty;
    public decimal QtyReceived { get; set; }
    public decimal QtyRemaining { get; set; }
    public decimal UnitCost { get; set; }
    public DateTime ReceivedOn { get; set; } = DateTime.UtcNow.Date;
}

public sealed class TaxRuleSet : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow.Date;
    public bool Active { get; set; } = true;
    public string RulesJson { get; set; } = "[]"; // [{ hsn, rate, cess }]
}

