using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Bom : BaseEntity
{
    public Guid ProductId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Version { get; set; } = "1";
    public bool Active { get; set; } = true;
    public string Notes { get; set; } = string.Empty;
}

public sealed class BomItem : BaseEntity
{
    public Guid BomId { get; set; }
    public Guid ComponentProductId { get; set; }
    public decimal Qty { get; set; }
    public string Uom { get; set; } = "Nos";
    public decimal ScrapPercent { get; set; }
}

public sealed class WorkOrder : BaseEntity
{
    public Guid BomId { get; set; }
    public Guid ProductId { get; set; }
    public decimal QtyPlanned { get; set; }
    public decimal QtyProduced { get; set; }
    public string Status { get; set; } = "draft"; // draft|released|in-progress|completed|cancelled
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    public Guid? BranchId { get; set; }
}

public sealed class WorkOrderOperation : BaseEntity
{
    public Guid WorkOrderId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int Sequence { get; set; }
    public string Status { get; set; } = "pending"; // pending|running|done
    public decimal MinutesPlanned { get; set; }
    public decimal MinutesActual { get; set; }
}

public sealed class SubcontractOrder : BaseEntity
{
    public Guid WorkOrderId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string Status { get; set; } = "draft"; // draft|sent|received|closed
    public decimal Qty { get; set; }
    public decimal Rate { get; set; }
    public DateTime? DueDate { get; set; }
}
