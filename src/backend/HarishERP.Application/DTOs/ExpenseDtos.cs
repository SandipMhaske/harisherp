namespace HarishERP.Application.DTOs;

public record ExpenseDto(
    Guid Id,
    DateTime Date,
    string Description,
    string Category,
    decimal Amount,
    decimal GstAmount,
    decimal GstPercent,
    string VendorName,
    string VendorGstin,
    string InvoiceNo,
    string PaymentMode,
    bool Interstate,
    string Note,
    int AttachmentCount = 0);

public record CreateExpenseRequest(
    DateTime? Date = null,
    string? Description = null,
    string? Category = null,
    decimal Amount = 0,
    decimal GstAmount = 0,
    decimal GstPercent = 0,
    string? VendorName = null,
    string? VendorGstin = null,
    string? InvoiceNo = null,
    string? PaymentMode = null,
    bool Interstate = false,
    string? Note = null);