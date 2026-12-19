using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class DeliveryPerson : BaseEntity
{
    public string? LegacyId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public Guid? EmployeeId { get; set; } // link to employee/user for driver app access
    public string VehicleNo { get; set; } = string.Empty;
}

public sealed class Delivery : BaseEntity
{
    public string? LegacyId { get; set; }
    // Legacy-only fields (paymentMode, returns, returnReason, currency, advanceAmount)
    // are kept verbatim here so the JSON migration loses none of them.
    public string LegacySnapshotJson { get; set; } = "{}";
    public Guid? BillId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string ClientName { get; set; } = string.Empty;
    public string ClientPhone { get; set; } = string.Empty;
    public string DeliveryAddress { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public Guid? DeliveryPersonId { get; set; }
    public string DeliveryPersonName { get; set; } = string.Empty;
    public DateTime? OutDate { get; set; }
    public string Note { get; set; } = string.Empty;
    public string Status { get; set; } = "ready-for-delivery";
    public string Purpose { get; set; } = "delivery"; // delivery | collection
    public string PaymentOutcome { get; set; } = string.Empty;
    public string PaymentMode { get; set; } = string.Empty; // cash|upi|card|bank|prepaid|credit
    public decimal CollectedAmount { get; set; }
    public DateTime? SettledAt { get; set; }
    public DateTime? AssignedAt { get; set; }
    public DateTime? PickedUpAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string FailureReason { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string ProofNote { get; set; } = string.Empty;
    public string ProofPhotoPath { get; set; } = string.Empty;
    public string SignaturePath { get; set; } = string.Empty;
    public double? DeliveryLat { get; set; }
    public double? DeliveryLng { get; set; }
    public string OtpHash { get; set; } = string.Empty;
    public DateTime? OtpExpiresAtUtc { get; set; }
    public int OtpAttempts { get; set; }
    public bool OtpVerified { get; set; }
}
