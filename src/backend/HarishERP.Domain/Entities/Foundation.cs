using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

// ---------------------------------------------------------------------------
// Global reference data (TenantKey null = shared; tenants read, never write).
// ---------------------------------------------------------------------------

public sealed class Country : BaseEntity
{
    public string Code { get; set; } = string.Empty;          // ISO 3166-1 alpha-2
    public string Iso3 { get; set; } = string.Empty;          // ISO 3166-1 alpha-3
    public string Name { get; set; } = string.Empty;
    public string DialCode { get; set; } = string.Empty;      // +91
    public string CurrencyCode { get; set; } = string.Empty;  // ISO 4217
    public bool IsActive { get; set; } = true;
}

public sealed class StateRegion : BaseEntity
{
    public string CountryCode { get; set; } = "IN";
    public string Code { get; set; } = string.Empty;           // MH
    public string GstStateCode { get; set; } = string.Empty;   // 27
    public string LgdCode { get; set; } = string.Empty;        // LGD external key, imported
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "state";                // state | union-territory | other
    public bool IsActive { get; set; } = true;
}

public sealed class Currency : BaseEntity
{
    public string Code { get; set; } = string.Empty;           // ISO 4217
    public string Name { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public int DecimalPrecision { get; set; } = 2;
    public bool IsActive { get; set; } = true;
}

public sealed class UnitOfMeasurement : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Symbol { get; set; } = string.Empty;
    public string GstUqcCode { get; set; } = string.Empty;     // GST unit quantity code, when one exists
    public string Kind { get; set; } = "count";                // count | weight | volume | length | area | time
    public bool IsActive { get; set; } = true;
}

public sealed class PaymentMethodDefinition : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

// Flat enumerations (address types, contact types, return reasons, ...). One table is
// enough because every row has the same shape; distinct attributes get their own table.
public sealed class ReferenceLookup : BaseEntity
{
    public string Domain { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

// ---------------------------------------------------------------------------
// Statutory reference data. Rows are append-only by effective date: a rate change
// adds a row, it never rewrites history. No statutory rates are seeded; they are
// imported by an administrator with source and verification metadata.
// ---------------------------------------------------------------------------

public sealed class GstTaxRate : BaseEntity
{
    public string Code { get; set; } = string.Empty;           // GST-18
    public string Description { get; set; } = string.Empty;
    public decimal Rate { get; set; }                          // percent
    public DateTime EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public string Source { get; set; } = string.Empty;         // CBIC notification
    public string SourceReference { get; set; } = string.Empty;
    public DateTime? PublishedAt { get; set; }
    public DateTime? LastVerifiedAt { get; set; }
    public int Version { get; set; } = 1;
    public string Status { get; set; } = "unverified";         // unverified | verified | superseded
    public bool IsActive { get; set; } = true;
}

// ---------------------------------------------------------------------------
// Tenant-owned master data.
// ---------------------------------------------------------------------------

public sealed class Supplier : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Gstin { get; set; } = string.Empty;
    public string Pan { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string PaymentTerms { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class LedgerAccount : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "asset";                // asset | liability | equity | income | expense
    public string? GroupCode { get; set; }
    public bool IsGroup { get; set; }
    public bool IsActive { get; set; } = true;
}

// ---------------------------------------------------------------------------
// Scoped configuration. One table instead of seven duplicated scope tables.
// Precedence is resolved in code: platform < country < industry < tenant
// < company < branch < user.
// ---------------------------------------------------------------------------

public static class ConfigurationScopes
{
    public const string Platform = "platform";
    public const string Country = "country";
    public const string Industry = "industry";
    public const string Tenant = "tenant";
    public const string Company = "company";
    public const string Branch = "branch";
    public const string User = "user";

    // Lowest precedence first. Index in this array is the rank.
    public static readonly string[] Order =
        [Platform, Country, Industry, Tenant, Company, Branch, User];
}

public sealed class ConfigurationEntry : BaseEntity
{
    public string Scope { get; set; } = ConfigurationScopes.Platform;
    public string? ScopeRef { get; set; }                      // country code, industry key, tenant key, company/branch/user id
    public string Key { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "null";
    public bool IsActive { get; set; } = true;
}

public sealed class ConfigurationHistory : BaseEntity
{
    public Guid EntryId { get; set; }
    public string Scope { get; set; } = string.Empty;
    public string? ScopeRef { get; set; }
    public string Key { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;         // created | updated | deactivated
    public string? OldValueJson { get; set; }
    public string? NewValueJson { get; set; }
    public string? ChangedByUserId { get; set; }
    public DateTime ChangedAtUtc { get; set; } = DateTime.UtcNow;
}

// Runs of idempotent seeders are recorded so an upgrade never re-applies old data.
public sealed class SeedHistory : BaseEntity
{
    public string SeedName { get; set; } = string.Empty;
    public int Version { get; set; }
    public int RowsWritten { get; set; }
    public DateTime AppliedAtUtc { get; set; } = DateTime.UtcNow;
}
