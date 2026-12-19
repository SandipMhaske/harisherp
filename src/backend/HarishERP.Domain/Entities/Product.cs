using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Hsn { get; set; } = string.Empty;
    public decimal PurchasePrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxPercent { get; set; }
    public string Unit { get; set; } = "Nos";
    public decimal Stock { get; set; }
    public decimal MinStock { get; set; }
    public string Description { get; set; } = string.Empty;
    public string ExpiryTracking { get; set; } = "none";
    public int ShelfLifeDays { get; set; }
    public int WarningDays { get; set; } = 30;
    public int MinSaleableDays { get; set; }
    public decimal ReorderQty { get; set; }
    public string ValuationMethod { get; set; } = "weighted-avg";
    public decimal AverageCost { get; set; }
    public bool TrackSerial { get; set; }
}