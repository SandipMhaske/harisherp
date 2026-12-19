using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class SalesmanAssignment : BaseEntity
{
    public Guid EmployeeId { get; set; }
    public Guid? UserId { get; set; }
    public string SalesmanCode { get; set; } = string.Empty;
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? ReportingManagerEmployeeId { get; set; }
    public Guid? WarehouseGodownId { get; set; }
    public string Status { get; set; } = "active";
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? EffectiveTo { get; set; }
}

public sealed class SalesTerritory : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? CompanyId { get; set; }
    public Guid? BranchId { get; set; }
    public string State { get; set; } = string.Empty;
    public string District { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Area { get; set; } = string.Empty;
    public string PinCodes { get; set; } = string.Empty;
    public Guid? ManagerEmployeeId { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class SalesRoute : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? TerritoryId { get; set; }
    public Guid? SalesmanAssignmentId { get; set; }
    public string VisitFrequency { get; set; } = "weekly";
    public string WorkingDays { get; set; } = "Mon,Tue,Wed,Thu,Fri,Sat";
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool Active { get; set; } = true;
    public List<SalesRouteStop> Stops { get; set; } = new();
}

public sealed class SalesRouteStop
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesRouteId { get; set; }
    public Guid ClientId { get; set; }
    public int Sequence { get; set; }
    public string VisitWindow { get; set; } = string.Empty;
}

public sealed class SalesmanCustomerAssignment : BaseEntity
{
    public Guid SalesmanAssignmentId { get; set; }
    public Guid ClientId { get; set; }
    public Guid? TerritoryId { get; set; }
    public Guid? RouteId { get; set; }
    public DateTime EffectiveFrom { get; set; } = DateTime.UtcNow.Date;
    public DateTime? EffectiveTo { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class CustomerVisit : BaseEntity
{
    public Guid SalesmanAssignmentId { get; set; }
    public Guid ClientId { get; set; }
    public Guid? RouteId { get; set; }
    public Guid? RouteStopId { get; set; }
    public DateTime PlannedAt { get; set; }
    public DateTime? CheckedInAt { get; set; }
    public DateTime? CheckedOutAt { get; set; }
    public string CheckInLat { get; set; } = string.Empty;
    public string CheckInLng { get; set; } = string.Empty;
    public string CheckOutLat { get; set; } = string.Empty;
    public string CheckOutLng { get; set; } = string.Empty;
    public string Status { get; set; } = "planned";
    public string Outcome { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public sealed class SalesTarget : BaseEntity
{
    public Guid? SalesmanAssignmentId { get; set; }
    public Guid? BranchId { get; set; }
    public Guid? TerritoryId { get; set; }
    public string PeriodType { get; set; } = "monthly";
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }
    public decimal SalesTargetAmount { get; set; }
    public decimal CollectionTargetAmount { get; set; }
    public int NewCustomerTarget { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public sealed class SalesLead : BaseEntity
{
    public Guid? SalesmanAssignmentId { get; set; }
    public string BusinessName { get; set; } = string.Empty;
    public string ContactName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Gstin { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Pin { get; set; } = string.Empty;
    public string Status { get; set; } = "draft";
    public string RejectionReason { get; set; } = string.Empty;
    public Guid? ApprovedClientId { get; set; }
}

public sealed class SalesmanDevice : BaseEntity
{
    public Guid? SalesmanAssignmentId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string DeviceName { get; set; } = string.Empty;
    public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    public DateTime? LastSyncAt { get; set; }
    public bool Revoked { get; set; }
}

public sealed class MobileSyncOperation : BaseEntity
{
    public string OperationId { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public string EntityType { get; set; } = string.Empty;
    public string EntityId { get; set; } = string.Empty;
    public string OperationType { get; set; } = string.Empty;
    public DateTime ClientTimestamp { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public string Status { get; set; } = "applied";
    public string Error { get; set; } = string.Empty;
}

public sealed class SalesmanAttendancePunch : BaseEntity
{
    public Guid SalesmanAssignmentId { get; set; }
    public DateTime Day { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public string StartLat { get; set; } = string.Empty;
    public string StartLng { get; set; } = string.Empty;
    public string EndLat { get; set; } = string.Empty;
    public string EndLng { get; set; } = string.Empty;
    public string Note { get; set; } = string.Empty;
}

public sealed class SalesIssue : BaseEntity
{
    public Guid? SalesmanAssignmentId { get; set; }
    public Guid? ClientId { get; set; }
    public string Type { get; set; } = "complaint"; // complaint|competitor|stock|other
    public string Subject { get; set; } = string.Empty;
    public string Details { get; set; } = string.Empty;
    public string Status { get; set; } = "open";
}

public sealed class TenantSfaConfiguration : BaseEntity
{
    public bool SfaEnabled { get; set; } = true;
    public bool GpsCheckInRequired { get; set; }
    public bool GpsCheckOutRequired { get; set; }
    public int VisitRadiusMeters { get; set; } = 200;
    public bool AllowOfflineOrders { get; set; } = true;
    public bool AllowOfflineCollections { get; set; } = true;
    public bool AllowOfflineCustomerCreate { get; set; } = false;
    public int MaxDevicesPerUser { get; set; } = 2;
    public string AllowedPaymentMethods { get; set; } = "cash,upi,bank,cheque";
    public string OrderWorkflow { get; set; } = "direct";
    public string CollectionWorkflow { get; set; } = "direct";
}
