using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class GodownStock : BaseEntity
{
    public Guid GodownId { get; set; }
    public Guid ProductId { get; set; }
    public Guid? BranchId { get; set; }
    public decimal Quantity { get; set; }
}