using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

// One row per accepted receipt POST, keyed by a hash of tenant + user + client idempotency key.
public sealed class ReceiptCommand : BaseEntity
{
    public string KeyHash { get; set; } = string.Empty;
    public string ResultJson { get; set; } = string.Empty;
}
