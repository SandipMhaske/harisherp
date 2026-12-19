namespace HarishERP.Application.DTOs;

public record DeliveryPersonDto(Guid Id, string Name, string Phone, bool Active, Guid? EmployeeId = null, string? VehicleNo = null);
public record CreateDeliveryPersonRequest(string Name, string? Phone = null, bool Active = true, Guid? EmployeeId = null, string? VehicleNo = null);

public record DeliveryDto(
    Guid Id,
    Guid? BillId,
    string InvoiceNumber,
    string ClientName,
    decimal TotalAmount,
    Guid? DeliveryPersonId,
    string DeliveryPersonName,
    DateTime? OutDate,
    string Note,
    string Status,
    string Purpose,
    string PaymentOutcome,
    decimal CollectedAmount,
    DateTime? SettledAt,
    string? ClientPhone = null,
    string? DeliveryAddress = null,
    string? PaymentMode = null,
    DateTime? AssignedAt = null,
    DateTime? PickedUpAt = null,
    DateTime? DeliveredAt = null,
    string? FailureReason = null,
    string? RecipientName = null,
    string? ProofNote = null,
    bool OtpVerified = false,
    double? DeliveryLat = null,
    double? DeliveryLng = null,
    DateTime? LocationUpdatedAtUtc = null);

public record CreateDeliveryRequest(
    Guid? BillId = null,
    string? InvoiceNumber = null,
    string? ClientName = null,
    decimal TotalAmount = 0,
    Guid? DeliveryPersonId = null,
    string? DeliveryPersonName = null,
    DateTime? OutDate = null,
    string? Note = null,
    string? Status = null,
    string? Purpose = null,
    string? ClientPhone = null,
    string? DeliveryAddress = null,
    string? PaymentMode = null);

public record UpdateDeliveryRequest(
    Guid? DeliveryPersonId = null,
    string? DeliveryPersonName = null,
    DateTime? OutDate = null,
    string? Note = null,
    string? Status = null,
    string? Purpose = null,
    string? PaymentOutcome = null,
    decimal? CollectedAmount = null,
    DateTime? SettledAt = null,
    string? ClientPhone = null,
    string? DeliveryAddress = null,
    string? PaymentMode = null,
    string? FailureReason = null,
    string? RecipientName = null,
    string? ProofNote = null,
    double? DeliveryLat = null,
    double? DeliveryLng = null);
