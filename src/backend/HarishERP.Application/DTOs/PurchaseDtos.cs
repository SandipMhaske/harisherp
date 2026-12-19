namespace HarishERP.Application.DTOs;

public record PurchaseItemDto(Guid Id, string Name, string Hsn, decimal Quantity, decimal Rate, decimal TaxPercent, decimal CessPercent);

public record PurchaseDto(
    Guid Id,
    DateTime Date,
    string SupplierName,
    string SupplierAddress,
    string SupplierGstin,
    string InvoiceNumber,
    decimal TotalAmount,
    decimal TotalTax,
    decimal TaxableAmount,
    bool ApplyRoundOff,
    decimal RoundOff,
    bool PricesIncludeTax,
    bool Interstate,
    string PaymentStatus,
    string Note,
    List<PurchaseItemDto> Items,
    decimal PaidAmount = 0,
    DateTime? LastPaymentDate = null);

public record CreatePurchaseItemRequest(string Name, string? Hsn = null, decimal Quantity = 0, decimal Rate = 0, decimal TaxPercent = 0, decimal CessPercent = 0);

public record CreatePurchaseRequest(
    DateTime? Date = null,
    string? SupplierName = null,
    string? SupplierAddress = null,
    string? SupplierGstin = null,
    string? InvoiceNumber = null,
    bool ApplyRoundOff = false,
    bool PricesIncludeTax = false,
    bool Interstate = false,
    string? PaymentStatus = null,
    string? Note = null,
    List<CreatePurchaseItemRequest>? Items = null);

public record CreatePurchasePaymentRequest(decimal Amount, string? Mode = null, DateTime? Date = null);