using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Branch : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
}
