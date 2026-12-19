using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Receipt : BaseEntity
{
    public string? LegacyId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public string ReceiptNo { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ClientAddress { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; } = "cash";
    public string ReferenceNo { get; set; } = string.Empty;
    public string? AgainstInvoice { get; set; }
    public Guid? InvoiceId { get; set; }
    public string? BillId { get; set; }
    public string Note { get; set; } = string.Empty;
    public string Currency { get; set; } = "INR";
    public string Source { get; set; } = "manual";
}