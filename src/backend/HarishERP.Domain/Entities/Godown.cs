using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Godown : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
}