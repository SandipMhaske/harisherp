namespace HarishERP.Application.DTOs;

public record TemplateDto(Guid Id, string Name, string Content, bool IsDefault);
public record CreateTemplateRequest(string Name, string? Content = null, bool IsDefault = false);

public record StockMoveDto(Guid Id, Guid ProductId, string Type, Guid? FromGodown, Guid? ToGodown, Guid? Godown, decimal Delta, decimal Qty, string Reason, string Note, DateTime Date, Guid? BranchId = null);
public record CreateStockMoveRequest(Guid ProductId, string? Type = null, Guid? FromGodown = null, Guid? ToGodown = null, Guid? Godown = null, decimal Delta = 0, decimal Qty = 0, string? Reason = null, string? Note = null, DateTime? Date = null, Guid? BranchId = null);

public record ProductBatchDto(Guid Id, Guid ProductId, string BatchNumber, DateTime? ManufacturingDate, DateTime? ExpiryDate, string SupplierName, string SupplierGstin, string PurchaseId, decimal Quantity, decimal AvailableQty, decimal ReturnedQty, decimal WrittenOffQty, decimal PurchaseRate, decimal Mrp, decimal SellingPrice, bool Blocked, bool Quarantined, string Status);
public record CreateProductBatchRequest(Guid ProductId, string BatchNumber, DateTime? ManufacturingDate = null, DateTime? ExpiryDate = null, string? SupplierName = null, string? SupplierGstin = null, string? PurchaseId = null, decimal Quantity = 0, decimal AvailableQty = 0, decimal PurchaseRate = 0, decimal Mrp = 0, decimal SellingPrice = 0);
public record UpdateProductBatchRequest(string? BatchNumber = null, DateTime? ManufacturingDate = null, DateTime? ExpiryDate = null, string? SupplierName = null, string? SupplierGstin = null, string? PurchaseId = null, decimal? Quantity = null, decimal? AvailableQty = null, decimal? PurchaseRate = null, decimal? Mrp = null, decimal? SellingPrice = null, bool? Blocked = null, bool? Quarantined = null, string? Status = null);
public record BatchActionRequest(string? Action = null, decimal Qty = 0, string? Reason = null);