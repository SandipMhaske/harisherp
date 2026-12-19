using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class SalesOrder : BaseEntity
{
    public string OrderNumber { get; set; } = string.Empty;
    public Guid? ClientId { get; set; }
    public string ClientNameSnapshot { get; set; } = string.Empty;
    public DateTime OrderDate { get; set; } = DateTime.UtcNow.Date;
    public string Status { get; set; } = "open"; // open|confirmed|converted|cancelled
    public decimal Total { get; set; }
    public string Note { get; set; } = string.Empty;
    public List<SalesOrderItem> Items { get; set; } = new();
}

public sealed class SalesOrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SalesOrderId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineTotal { get; set; }
}

public sealed class ReturnOrder : BaseEntity
{
    public string ReturnNumber { get; set; } = string.Empty;
    public Guid? InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public Guid? ClientId { get; set; }
    public string ClientNameSnapshot { get; set; } = string.Empty;
    public DateTime ReturnDate { get; set; } = DateTime.UtcNow.Date;
    public string Reason { get; set; } = string.Empty;
    public decimal Total { get; set; }
    public List<ReturnOrderItem> Items { get; set; } = new();
}

public sealed class ReturnOrderItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ReturnOrderId { get; set; }
    public Guid? ProductId { get; set; }
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Rate { get; set; }
    public decimal TaxPercent { get; set; }
    public decimal LineTotal { get; set; }
}