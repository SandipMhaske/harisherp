using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

// ---------------------------------------------------------------------------
// India reference-data package: dataset catalog, acquisition governance,
// geography, tax catalogs and finance/inventory reference extensions.
// Source-backed rows stay global (TenantKey null); tenant masters stay tenant-scoped.
// ---------------------------------------------------------------------------

// One row per dataset group. Status is deliberately explicit: seeded | imported |
// pending-source | template | deferred. No row claims more data than the database holds.
public sealed class ReferenceDataset : BaseEntity
{
    public string Code { get; set; } = string.Empty;          // IND-GEO-STATES
    public string Name { get; set; } = string.Empty;
    public string OwnershipLevel { get; set; } = "global";    // global | country | industry | tenant
    public string SourceName { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string RefreshCadence { get; set; } = string.Empty;
    public string Status { get; set; } = "pending-source";
    public int RecordCount { get; set; }
    public DateTime? LastImportedAtUtc { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public sealed class Language : BaseEntity
{
    public string Code { get; set; } = string.Empty;          // ISO 639-1 where available
    public string Name { get; set; } = string.Empty;
    public string NativeName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class TimeZoneDefinition : BaseEntity
{
    public string Code { get; set; } = string.Empty;          // IANA, Asia/Kolkata
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

// LGD is the external business key. Rows are never deleted on boundary changes;
// IsActive / merged-into handling keeps historical addresses resolvable.
public sealed class District : BaseEntity
{
    public Guid StateRegionId { get; set; }
    public string LgdCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameLocal { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class SubDistrict : BaseEntity
{
    public Guid DistrictId { get; set; }
    public string LgdCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameLocal { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class Village : BaseEntity
{
    public Guid SubDistrictId { get; set; }
    public string LgdCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string NameLocal { get; set; } = string.Empty;
    public string PinCode { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

// A PIN code is not unique: one PIN covers several post offices and localities.
// Deliberately no unique index on PinCode.
public sealed class PostalOffice : BaseEntity
{
    public string PinCode { get; set; } = string.Empty;
    public string OfficeName { get; set; } = string.Empty;
    public string OfficeType { get; set; } = string.Empty;
    public string DeliveryStatus { get; set; } = string.Empty;
    public string CircleName { get; set; } = string.Empty;
    public string RegionName { get; set; } = string.Empty;
    public string DivisionName { get; set; } = string.Empty;
    public string DistrictName { get; set; } = string.Empty;
    public string StateName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

// Standard and product-specific conversions. TenantKey inherited from BaseEntity.
public sealed class UnitConversion : BaseEntity
{
    public Guid? ProductId { get; set; }
    public string FromUnitCode { get; set; } = string.Empty;
    public string ToUnitCode { get; set; } = string.Empty;
    public decimal Factor { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class PaymentTermDefinition : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? Days { get; set; }
    public string Kind { get; set; } = "net";                  // net | advance | milestone | custom
    public bool IsActive { get; set; } = true;
}

// Tax components and supply treatments are classifications, not rates.
public sealed class TaxType : BaseEntity
{
    public string Code { get; set; } = string.Empty;          // CGST, IGST, EXEMPT, RCM, ...
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = "component";           // component | treatment
    public string CountryCode { get; set; } = "IN";
    public bool IsActive { get; set; } = true;
}

// Classification catalog, kept separate from rate schedules.
public sealed class HsnSacCode : BaseEntity
{
    public string Kind { get; set; } = "HSN";                 // HSN | SAC
    public string Code { get; set; } = string.Empty;
    public string ParentCode { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public string Source { get; set; } = string.Empty;
    public string SourceReference { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class GstNotification : BaseEntity
{
    public string NotificationNumber { get; set; } = string.Empty;
    public DateTime NotificationDate { get; set; }
    public DateTime EffectiveFrom { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string SourceDocumentHash { get; set; } = string.Empty;
    public string VerificationStatus { get; set; } = "unverified"; // unverified | verified | published
    public DateTime? VerifiedAtUtc { get; set; }
    public string Notes { get; set; } = string.Empty;
}

// ---------------------------------------------------------------------------
// Acquisition governance: staged preview -> explicit approval -> version row.
// ---------------------------------------------------------------------------
public sealed class ImportBatch : BaseEntity
{
    public string DatasetCode { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string SourceVersion { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string FileHash { get; set; } = string.Empty;
    public string Status { get; set; } = "previewed";          // previewed | applied | failed
    public int TotalRecords { get; set; }
    public int ValidRecords { get; set; }
    public int ErrorRecords { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public DateTime? AppliedAtUtc { get; set; }
    public string Message { get; set; } = string.Empty;
}

public sealed class ImportStagedRow : BaseEntity
{
    public Guid BatchId { get; set; }
    public int RowNumber { get; set; }
    public string DataJson { get; set; } = "{}";
    public bool IsValid { get; set; }
    public string Error { get; set; } = string.Empty;
}

public sealed class ReferenceDataVersion : BaseEntity
{
    public string DatasetCode { get; set; } = string.Empty;
    public int Version { get; set; }
    public string SourceVersion { get; set; } = string.Empty;
    public string SourceHash { get; set; } = string.Empty;
    public int RecordCount { get; set; }
    public DateTime ImportedAtUtc { get; set; } = DateTime.UtcNow;
    public string ImportedBy { get; set; } = string.Empty;
    public string Status { get; set; } = "published";
}
