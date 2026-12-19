using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

// One row per accepted financial POST, keyed by tenant + user + command kind + client key.
public sealed class FinancialCommand : BaseEntity
{
    public string KeyHash { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string ResultJson { get; set; } = string.Empty;
}
