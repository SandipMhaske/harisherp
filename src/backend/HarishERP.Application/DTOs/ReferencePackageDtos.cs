namespace HarishERP.Application.DTOs;

public record ReferenceDatasetDto(
    string Code, string Name, string OwnershipLevel, string SourceName, string SourceUrl,
    string License, string RefreshCadence, string Status, int RecordCount,
    DateTime? LastImportedAtUtc, string Notes);

public record LanguageDto(string Code, string Name, string NativeName, bool IsActive);
public record TimeZoneDto(string Code, string Name, bool IsActive);

public record PaymentTermDto(Guid Id, string Code, string Name, int? Days, string Kind, bool IsActive, bool IsTenantOwned);
public sealed class SavePaymentTermRequest
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? Days { get; set; }
    public string Kind { get; set; } = "net";
    public bool IsActive { get; set; } = true;
}

public record DistrictDto(Guid Id, string LgdCode, string Name, string NameLocal, bool IsActive);
public record SubDistrictDto(Guid Id, string LgdCode, string Name, string NameLocal, bool IsActive);
public record VillageDto(Guid Id, string LgdCode, string Name, string NameLocal, string PinCode, bool IsActive);
public record PostalOfficeDto(
    string PinCode, string OfficeName, string OfficeType, string DeliveryStatus,
    string CircleName, string RegionName, string DivisionName, string DistrictName, string StateName);

public record TaxTypeDto(string Code, string Name, string Kind, string CountryCode, bool IsActive);
public record HsnSacDto(string Kind, string Code, string ParentCode, string Description, string Source, bool IsActive);
public record GstNotificationDto(
    Guid Id, string NotificationNumber, DateTime NotificationDate, DateTime EffectiveFrom,
    string SourceUrl, string VerificationStatus, DateTime? VerifiedAtUtc, string Notes);

public record UnitConversionDto(
    Guid Id, Guid? ProductId, string FromUnitCode, string ToUnitCode, decimal Factor,
    DateTime? EffectiveFrom, DateTime? EffectiveTo, bool IsActive);

public sealed class SaveUnitConversionRequest
{
    public Guid? ProductId { get; set; }
    public string FromUnitCode { get; set; } = string.Empty;
    public string ToUnitCode { get; set; } = string.Empty;
    public decimal Factor { get; set; }
    public DateTime? EffectiveFrom { get; set; }
    public DateTime? EffectiveTo { get; set; }
    public bool IsActive { get; set; } = true;
}

public record ImportBatchDto(
    Guid Id, string DatasetCode, string SourceName, string SourceVersion, string SourceUrl,
    string License, string FileName, string FileHash, string Status, int TotalRecords,
    int ValidRecords, int ErrorRecords, DateTime CreatedAtUtc, DateTime? AppliedAtUtc, string Message);

public record ImportErrorDto(int RowNumber, string Error, string DataJson);public record ImportPreviewResult(ImportBatchDto Batch, IReadOnlyList<ImportErrorDto> Errors);

public record ImportApplyResult(
    Guid BatchId, string Status, int Inserted, int Updated, int Skipped, int Failed, string Message);

public record ReferenceVersionDto(
    string DatasetCode, int Version, string SourceVersion, string SourceHash,
    int RecordCount, DateTime ImportedAtUtc, string ImportedBy, string Status);

public record LocationSearchResult(string Level, string Name, string Code, string PinCode);

public sealed class ImportPreviewRequest
{
    public string DatasetCode { get; set; } = string.Empty;
    public string SourceName { get; set; } = string.Empty;
    public string SourceVersion { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string License { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
}
