using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Invoice : BaseEntity
{
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceType { get; set; } = "tax-invoice";
    public string OriginalInvoiceRef { get; set; } = string.Empty;
    public Guid? ClientId { get; set; }
    public string ClientNameSnapshot { get; set; } = string.Empty;
    public bool ReverseCharge { get; set; }
    public string PlaceOfSupply { get; set; } = "";
    public string ClientGstinSnapshot { get; set; } = "";
    public bool ClientIsSEZ { get; set; }
    public DateTime InvoiceDate { get; set; } = DateTime.UtcNow.Date;
    public DateTime? DueDate { get; set; }
    public string Currency { get; set; } = "INR";
    /// <summary>Display-only FX rate to the base currency (legacy `exchangeRate`); stored totals stay in the invoice currency.</summary>
    public decimal ExchangeRate { get; set; } = 1m;
    public decimal Subtotal { get; set; }
    public decimal TotalDiscount { get; set; }
    public decimal TaxableAmount { get; set; }
    public decimal Cgst { get; set; }
    public decimal Sgst { get; set; }
    public decimal Utgst { get; set; }
    public decimal Igst { get; set; }
    public decimal Cess { get; set; }
    public decimal TcsAmount { get; set; }
    public decimal TdsAmount { get; set; }
    public decimal RoundOff { get; set; }
    public decimal InvoiceDiscountAmount { get; set; }
    public string InvoiceDiscountType { get; set; } = "fixed";
    public decimal InvoiceDiscountValue { get; set; }
    public decimal Total { get; set; }
    public decimal NetReceivable { get; set; }
    public decimal TotalTaxAmount { get; set; }
    public bool IsInterstate { get; set; }
    public bool IsIntraUT { get; set; }
    public bool TaxInclusive { get; set; }
    public string PaymentStatus { get; set; } = "unpaid";
    public decimal PaidAmount { get; set; }
    public string? DocumentSnapshot { get; set; }
    public bool IsTrashed { get; set; }
    public DateTime? TrashedAtUtc { get; set; }
    public string TaxSchemaVersion { get; set; } = "";
    public string EInvoiceIrn { get; set; } = "";
    public string EInvoiceStatus { get; set; } = ""; // pending|generated|cancelled|failed
    public string EInvoiceAckNo { get; set; } = "";
    public DateTime? EInvoiceAckAt { get; set; }
    public string EInvoiceQrPayload { get; set; } = "";
    public string EInvoiceCancelReason { get; set; } = "";
    public string EWayBillNo { get; set; } = "";
    public string EWayBillStatus { get; set; } = ""; // draft|generated|cancelled|extended
    public DateTime? EWayBillValidUpto { get; set; }
    public string EWayBillCancelReason { get; set; } = "";
    public string TransportPayloadJson { get; set; } = "";
    public string LutNumberSnapshot { get; set; } = "";
    public List<InvoiceItem> Items { get; set; } = new();
    public List<InvoicePayment> Payments { get; set; } = new();
}

public sealed class InvoiceItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid InvoiceId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string HsnCodeSnapshot { get; set; } = string.Empty;
    public string Unit { get; set; } = "Nos";
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal Discount { get; set; }
    public string DiscountType { get; set; } = "fixed";
    public decimal TaxPercent { get; set; }
    public decimal CessPercent { get; set; }
    public decimal Taxable { get; set; }
    public decimal Tax { get; set; }
    public decimal Cess { get; set; }
    public decimal LineTotal { get; set; }
    /// <summary>FEFO batch allocations for a sale line, e.g. [{"batchId":"...","qty":2}].</summary>
    public string BatchAllocationsJson { get; set; } = "";
    public decimal FreeQty { get; set; }
    public string SerialNumbersJson { get; set; } = "";
}

public sealed class InvoicePayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string? LegacyId { get; set; }
    public Guid InvoiceId { get; set; }
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow.Date;
    public decimal Amount { get; set; }
    public string PaymentMode { get; set; } = string.Empty;
    public string ReferenceNumber { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public Guid? CreditTargetBillId { get; set; }
    public string? CreditSourceBillIds { get; set; }
}