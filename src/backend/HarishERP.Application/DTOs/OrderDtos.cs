namespace HarishERP.Application.DTOs;

public record SalesOrderItemDto(Guid Id, Guid? ProductId, string ProductName, decimal Quantity, decimal Rate, decimal TaxPercent, decimal LineTotal);
public record SalesOrderDto(Guid Id, string OrderNumber, Guid? ClientId, string ClientName, DateTime OrderDate, string Status, decimal Total, string Note, List<SalesOrderItemDto> Items);
public record CreateSalesOrderItemRequest(Guid? ProductId = null, string? ProductName = null, decimal Quantity = 0, decimal Rate = 0, decimal TaxPercent = 0);
public record CreateSalesOrderRequest(string? OrderNumber = null, Guid? ClientId = null, string? ClientName = null, DateTime? OrderDate = null, string? Status = null, string? Note = null, List<CreateSalesOrderItemRequest>? Items = null);

public record ReturnOrderItemDto(Guid Id, Guid? ProductId, string ProductName, decimal Quantity, decimal Rate, decimal TaxPercent, decimal LineTotal);
public record ReturnOrderDto(Guid Id, string ReturnNumber, Guid? InvoiceId, string InvoiceNumber, Guid? ClientId, string ClientName, DateTime ReturnDate, string Reason, decimal Total, List<ReturnOrderItemDto> Items);
public record CreateReturnOrderItemRequest(Guid? ProductId = null, string? ProductName = null, decimal Quantity = 0, decimal Rate = 0, decimal TaxPercent = 0);
public record CreateReturnOrderRequest(string? ReturnNumber = null, Guid? InvoiceId = null, string? InvoiceNumber = null, Guid? ClientId = null, string? ClientName = null, DateTime? ReturnDate = null, string? Reason = null, List<CreateReturnOrderItemRequest>? Items = null);