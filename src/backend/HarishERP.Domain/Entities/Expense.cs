using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Expense : BaseEntity
{
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal GstAmount { get; set; }
    public decimal GstPercent { get; set; }
    public string VendorName { get; set; } = string.Empty;
    public string VendorGstin { get; set; } = string.Empty;
    public string InvoiceNo { get; set; } = string.Empty;
    public string PaymentMode { get; set; } = "Cash";
    public bool Interstate { get; set; }
    public string Note { get; set; } = string.Empty;
}