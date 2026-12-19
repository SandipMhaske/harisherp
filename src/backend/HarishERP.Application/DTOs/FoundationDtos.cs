using System.Text.Json;

namespace HarishERP.Application.DTOs;

// Reference data DTOs (read-only to tenants).
public record CountryDto(string Code, string Iso3, string Name, string DialCode, string CurrencyCode, bool IsActive);
public record StateRegionDto(string CountryCode, string Code, string GstStateCode, string Name, string Kind, bool IsActive);
public record CurrencyDto(string Code, string Name, string Symbol, int DecimalPrecision, bool IsActive);
public record UnitDto(Guid Id, string Code, string Name, string Kind, bool IsActive, bool IsTenantOwned);
public record PaymentMethodDto(Guid Id, string Code, string Name, bool IsActive, bool IsTenantOwned);
public record LookupDto(Guid Id, string Domain, string Code, string Name, int SortOrder, bool IsTenantOwned);

public sealed class SaveUnitRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "count";
    public bool IsActive { get; set; } = true;
}

public sealed class SavePaymentMethodRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class SaveLookupRequest
{
    public string Domain { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public record CreateGstRateRequest(
    string Code,
    string Description,
    decimal Rate,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo,
    string Source,
    string SourceReference,
    DateTime? PublishedAt,
    DateTime? LastVerifiedAt,
    bool Verified);

public record GstRateDto(
    Guid Id, string Code, string Description, decimal Rate,
    DateTime EffectiveFrom, DateTime? EffectiveTo, string Source, string SourceReference,
    DateTime? PublishedAt, DateTime? LastVerifiedAt, int Version, string Status);

// Master data.
public record SupplierDto(
    Guid Id, string Name, string Gstin, string Pan, string Address, string City, string State,
    string Country, string Email, string Phone, string PaymentTerms, bool IsActive);

public sealed class SaveSupplierRequest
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

public record LedgerAccountDto(Guid Id, string Code, string Name, string Type, string? GroupCode, bool IsGroup, bool IsActive);

public sealed class ImportAccountsRequest
{
    public List<ImportAccountRow> Accounts { get; set; } = [];
}

public sealed class ImportAccountRow
{
    public string? Code { get; set; }
    public string? Name { get; set; }
    public string? Type { get; set; }
    public string? Group { get; set; }
    public bool IsGroup { get; set; }
}

public sealed class SaveLedgerAccountRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = "asset";
    public string? GroupCode { get; set; }
    public bool IsGroup { get; set; }
    public bool IsActive { get; set; } = true;
}

// Scoped configuration.
public sealed class SetConfigurationRequest
{
    public string Key { get; set; } = string.Empty;
    public string Scope { get; set; } = "tenant";
    public string? ScopeRef { get; set; }
    public JsonElement Value { get; set; }
    public bool IsActive { get; set; } = true;
}

public record ConfigurationValueDto(string Key, JsonElement Value, string SourceScope);
public record ConfigurationEntryDto(Guid Id, string Scope, string? ScopeRef, string Key, JsonElement Value, bool IsActive);
public record ConfigurationHistoryDto(
    Guid Id, string Key, string Scope, string? ScopeRef, string Action,
    string? OldValueJson, string? NewValueJson, string? ChangedByUserId, DateTime ChangedAtUtc);
