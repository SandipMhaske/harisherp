namespace HarishERP.Application.DTOs;

public record SfaConfigDto(bool SfaEnabled, bool GpsCheckInRequired, bool GpsCheckOutRequired, int VisitRadiusMeters, bool AllowOfflineOrders, bool AllowOfflineCollections, bool AllowOfflineCustomerCreate, int MaxDevicesPerUser, string AllowedPaymentMethods, string OrderWorkflow, string CollectionWorkflow);
public record SaveSfaConfigRequest(bool SfaEnabled, bool GpsCheckInRequired, bool GpsCheckOutRequired, int VisitRadiusMeters, bool AllowOfflineOrders, bool AllowOfflineCollections, bool AllowOfflineCustomerCreate, int MaxDevicesPerUser, string? AllowedPaymentMethods, string? OrderWorkflow, string? CollectionWorkflow);

public record SalesmanAssignmentDto(Guid Id, Guid EmployeeId, string EmployeeName, string SalesmanCode, Guid? BranchId, Guid? ReportingManagerEmployeeId, Guid? WarehouseGodownId, string Status, DateTime EffectiveFrom, DateTime? EffectiveTo);
public record SaveSalesmanAssignmentRequest(Guid EmployeeId, string? SalesmanCode, Guid? BranchId, Guid? ReportingManagerEmployeeId, Guid? WarehouseGodownId, string? Status, DateTime? EffectiveFrom, DateTime? EffectiveTo);

public record SalesTerritoryDto(Guid Id, string Code, string Name, Guid? BranchId, string State, string District, string City, string Area, string PinCodes, Guid? ManagerEmployeeId, bool Active);
public record SaveSalesTerritoryRequest(string Code, string Name, Guid? BranchId, string? State, string? District, string? City, string? Area, string? PinCodes, Guid? ManagerEmployeeId, bool Active);

public record SalesRouteStopDto(Guid? Id, Guid ClientId, string ClientName, int Sequence, string? VisitWindow);
public record SalesRouteDto(Guid Id, string Code, string Name, Guid? TerritoryId, Guid? SalesmanAssignmentId, string VisitFrequency, string WorkingDays, DateTime? EffectiveFrom, DateTime? EffectiveTo, bool Active, List<SalesRouteStopDto> Stops);
public record SaveSalesRouteRequest(string Code, string Name, Guid? TerritoryId, Guid? SalesmanAssignmentId, string? VisitFrequency, string? WorkingDays, DateTime? EffectiveFrom, DateTime? EffectiveTo, bool Active, List<SaveSalesRouteStopRequest>? Stops);
public record SaveSalesRouteStopRequest(Guid ClientId, int Sequence, string? VisitWindow);

public record CustomerAssignmentDto(Guid Id, Guid SalesmanAssignmentId, Guid ClientId, string ClientName, Guid? TerritoryId, Guid? RouteId, DateTime EffectiveFrom, DateTime? EffectiveTo, bool Active);
public record SaveCustomerAssignmentRequest(Guid SalesmanAssignmentId, Guid ClientId, Guid? TerritoryId, Guid? RouteId, DateTime? EffectiveFrom, DateTime? EffectiveTo, bool Active);

public record VisitDto(Guid Id, Guid SalesmanAssignmentId, Guid ClientId, string ClientName, Guid? RouteId, DateTime PlannedAt, DateTime? CheckedInAt, DateTime? CheckedOutAt, string Status, string Outcome, string Notes);
public record PlanVisitRequest(Guid ClientId, Guid? RouteId, DateTime PlannedAt, string? Notes);
public record CheckInRequest(Guid VisitId, string? Lat, string? Lng);
public record CheckOutRequest(Guid VisitId, string? Lat, string? Lng, string? Outcome, string? Notes);

public record SalesTargetDto(Guid Id, Guid? SalesmanAssignmentId, Guid? BranchId, Guid? TerritoryId, string PeriodType, DateTime PeriodStart, DateTime PeriodEnd, decimal SalesTargetAmount, decimal CollectionTargetAmount, int NewCustomerTarget, string Notes);
public record SaveSalesTargetRequest(Guid? SalesmanAssignmentId, Guid? BranchId, Guid? TerritoryId, string? PeriodType, DateTime PeriodStart, DateTime PeriodEnd, decimal SalesTargetAmount, decimal CollectionTargetAmount, int NewCustomerTarget, string? Notes);

public record SalesLeadDto(Guid Id, Guid? SalesmanAssignmentId, string BusinessName, string ContactName, string Phone, string Email, string Gstin, string Address, string City, string State, string Pin, string Status, string RejectionReason, Guid? ApprovedClientId);
public record SaveSalesLeadRequest(string BusinessName, string? ContactName, string? Phone, string? Email, string? Gstin, string? Address, string? City, string? State, string? Pin);
public record LeadDecisionRequest(string? Reason);

public record SfaDashboardDto(int AssignedCustomers, int VisitsToday, int VisitsCompletedToday, int OpenOrders, decimal MonthSales, decimal MonthCollections, decimal Outstanding);

public record SyncPushRequest(string? DeviceId, List<SyncOperationDto> Operations);
public record SyncOperationDto(string OperationId, string DeviceId, string EntityType, string EntityId, string OperationType, DateTime ClientTimestamp, System.Text.Json.JsonElement Payload);
public record SyncPushResultDto(string OperationId, string Status, string? Error, string? ServerEntityId);

public record SfaCollectionRequest(Guid ClientId, decimal Amount, string? PaymentMode, string? ReferenceNo, string? Note, DateTime? Date, Guid? InvoiceId);
public record SfaOutstandingInvoiceDto(Guid InvoiceId, string InvoiceNumber, Guid? ClientId, string ClientName, DateTime InvoiceDate, DateTime? DueDate, decimal Total, decimal PaidAmount, decimal Balance, string PaymentStatus);
public record SfaCreateOrderRequest(Guid ClientId, string? Note, List<SfaCreateOrderItemRequest>? Items);
public record SfaCreateOrderItemRequest(Guid? ProductId, string? ProductName, decimal Quantity, decimal Rate, decimal TaxPercent, decimal? DiscountPercent = null);
public record RegisterDeviceRequest(string DeviceId, string? DeviceName);
public record SfaDeviceDto(Guid Id, Guid? SalesmanAssignmentId, string UserId, string DeviceId, string DeviceName, DateTime RegisteredAt, DateTime? LastSyncAt, bool Revoked);
public record SfaManagerSummaryDto(Guid AssignmentId, string EmployeeName, int AssignedCustomers, int VisitsToday, int VisitsCompletedToday, decimal MonthSales, decimal MonthCollections, decimal Outstanding);
public record SfaExpenseRequest(DateTime? Date, string? Category, decimal Amount, string? PaymentMode, string? Description, string? Note);
public record SaveCustomerGeoRequest(double? Latitude, double? Longitude);

public record SfaAttendancePunchRequest(string? Lat, string? Lng, string? Note);
public record SfaAttendanceDto(Guid Id, DateTime Day, DateTime? StartAt, DateTime? EndAt, string StartLat, string StartLng, string EndLat, string EndLng, string Note);

public record SfaIssueRequest(Guid? ClientId, string? Type, string Subject, string? Details);

