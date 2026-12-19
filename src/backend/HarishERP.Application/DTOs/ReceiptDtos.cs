namespace HarishERP.Application.DTOs;

public record ReceiptDto(
    Guid Id,
    DateTime Date,
    string ReceiptNo,
    string ClientName,
    string ClientAddress,
    decimal Amount,
    string PaymentMode,
    string ReferenceNo,
    string? AgainstInvoice,
    Guid? InvoiceId,
    string? BillId,
    string Note,
    string Currency,
    string Source);

public record CreateReceiptRequest(
    DateTime? Date = null,
    string? ReceiptNo = null,
    string? ClientName = null,
    string? ClientAddress = null,
    decimal Amount = 0,
    string? PaymentMode = null,
    string? ReferenceNo = null,
    string? AgainstInvoice = null,
    Guid? InvoiceId = null,
    string? BillId = null,
    string? Note = null,
    string? Currency = null,
    string? Source = null);