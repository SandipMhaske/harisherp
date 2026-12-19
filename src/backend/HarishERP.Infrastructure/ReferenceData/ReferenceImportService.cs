using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace HarishERP.Infrastructure.ReferenceData;

public sealed record ImportMeta(string SourceName, string SourceVersion, string SourceUrl, string License);

public interface IReferenceImportService
{
    Task<ImportPreviewResult> PreviewAsync(string datasetCode, ImportMeta meta, string fileName,
        string content, string userId, CancellationToken ct);
    Task<ImportApplyResult> ApplyAsync(Guid batchId, string userId, CancellationToken ct);
}

/// <summary>
/// Two-step reference-data import: preview validates every row and stores it, then an explicit
/// Owner/Admin apply writes it in one transaction and records a version. CSV and JSON are
/// accepted; XLSX is rejected with a clear message because no spreadsheet parser is installed.
/// </summary>
public sealed class ReferenceImportService(AppDbContext db) : IReferenceImportService
{
    private const int MaxRows = 250_000;

    private sealed class Row(Dictionary<string, string> values)
    {
        public string Get(params string[] names)
        {
            foreach (var name in names)
            {
                var key = Normalize(name);
                if (values.TryGetValue(key, out var value)) return (value ?? string.Empty).Trim();
            }
            return string.Empty;
        }

        public string AsJson() => JsonSerializer.Serialize(values);
    }

    private sealed class Context
    {
        public Dictionary<string, StateRegion> StatesByCode { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, StateRegion> StatesByGst { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, District> Districts { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, SubDistrict> SubDistricts { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Village> Villages { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PostalOffices { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Language> Languages { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, UnitOfMeasurement> Units { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, UnitConversion> Conversions { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, PaymentMethodDefinition> PaymentMethods { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, PaymentTermDefinition> PaymentTerms { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, TaxType> TaxTypes { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, HsnSacCode> HsnSac { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, GstNotification> Notifications { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, GstTaxRate> Rates { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PendingDistricts { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> PendingSubDistricts { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Seen { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<ImportPreviewResult> PreviewAsync(string datasetCode, ImportMeta meta, string fileName,
        string content, string userId, CancellationToken ct)
    {
        var dataset = await db.ReferenceDatasets.FirstOrDefaultAsync(d => d.Code == datasetCode, ct)
            ?? throw new ArgumentException("Unknown dataset code");
        if (!IsImportable(datasetCode)) throw new ArgumentException("This dataset is seeded or template-managed and does not accept file imports");
        if (datasetCode is "IND-GST" or "IND-HSN-SAC")
        {
            if (string.IsNullOrWhiteSpace(meta.SourceName) || string.IsNullOrWhiteSpace(meta.SourceVersion))
                throw new ArgumentException("Statutory imports require SourceName and SourceVersion");
        }

        var rows = Parse(content);
        if (rows.Count == 0) throw new ArgumentException("The file contains no data rows");
        if (rows.Count > MaxRows) throw new ArgumentException($"The file has {rows.Count} rows; the limit is {MaxRows}");

        var context = await LoadContextAsync(datasetCode, ct);
        var batch = new ImportBatch
        {
            DatasetCode = datasetCode,
            SourceName = meta.SourceName,
            SourceVersion = meta.SourceVersion,
            SourceUrl = meta.SourceUrl,
            License = meta.License,
            FileName = fileName,
            FileHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content))).ToLowerInvariant(),
            Status = "previewed",
            CreatedByUserId = userId,
            TotalRecords = rows.Count
        };

        var errors = new List<ImportErrorDto>();
        var rowNumber = 1; // header is line 1 in CSV
        foreach (var row in rows)
        {
            rowNumber++;
            var error = Validate(datasetCode, row, context);
            var staged = new ImportStagedRow
            {
                BatchId = batch.Id,
                RowNumber = rowNumber,
                DataJson = row.AsJson(),
                IsValid = error is null,
                Error = error ?? string.Empty
            };
            db.ImportStagedRows.Add(staged);
            if (error is null) batch.ValidRecords++;
            else
            {
                batch.ErrorRecords++;
                if (errors.Count < 100) errors.Add(new ImportErrorDto(rowNumber, error, row.AsJson()));
            }
        }

        db.ImportBatches.Add(batch);
        await db.SaveChangesAsync(ct);

        return new ImportPreviewResult(ToDto(batch), errors);
    }

    public async Task<ImportApplyResult> ApplyAsync(Guid batchId, string userId, CancellationToken ct)
    {
        var batch = await db.ImportBatches.FirstOrDefaultAsync(b => b.Id == batchId, ct)
            ?? throw new ArgumentException("Import batch not found");
        if (batch.Status != "previewed") throw new ArgumentException("Only a previewed batch can be applied");

        var staged = await db.ImportStagedRows.AsNoTracking()
            .Where(r => r.BatchId == batchId && r.IsValid).OrderBy(r => r.RowNumber).ToListAsync(ct);
        var context = await LoadContextAsync(batch.DatasetCode, ct);

        IDbContextTransaction? tx = db.Database.IsRelational() ? await db.Database.BeginTransactionAsync(ct) : null;
        try
        {
            var inserted = 0;
            var updated = 0;
            var skipped = 0;
            var processed = 0;

            foreach (var row in staged)
            {
                var values = JsonSerializer.Deserialize<Dictionary<string, string>>(row.DataJson) ?? [];
                var outcome = Apply(batch.DatasetCode, new Row(values), context, db);
                if (outcome == Outcome.Inserted) inserted++;
                else if (outcome == Outcome.Updated) updated++;
                else skipped++;

                if (++processed % 2000 == 0) await db.SaveChangesAsync(ct);
            }

            var dataset = await db.ReferenceDatasets.FirstOrDefaultAsync(d => d.Code == batch.DatasetCode, ct);
            var version = dataset is null
                ? 1
                : (await db.ReferenceDataVersions.Where(v => v.DatasetCode == batch.DatasetCode)
                    .MaxAsync(v => (int?)v.Version, ct) ?? 0) + 1;

            db.ReferenceDataVersions.Add(new ReferenceDataVersion
            {
                DatasetCode = batch.DatasetCode,
                Version = version,
                SourceVersion = batch.SourceVersion,
                SourceHash = batch.FileHash,
                RecordCount = inserted + updated,
                ImportedAtUtc = DateTime.UtcNow,
                ImportedBy = userId,
                Status = "published"
            });

            if (dataset is not null)
            {
                dataset.Status = "imported";
                dataset.LastImportedAtUtc = DateTime.UtcNow;
                dataset.RecordCount = await CountRecordsAsync(batch.DatasetCode, ct);
            }

            batch.Status = "applied";
            batch.AppliedAtUtc = DateTime.UtcNow;
            batch.Message = $"inserted={inserted}; updated={updated}; skipped={skipped}";
            await db.SaveChangesAsync(ct);
            if (tx is not null) { await tx.CommitAsync(ct); await tx.DisposeAsync(); }

            return new ImportApplyResult(batch.Id, "applied", inserted, updated, skipped, batch.ErrorRecords, batch.Message);
        }
        catch (Exception ex)
        {
            if (tx is not null) { await tx.RollbackAsync(ct); await tx.DisposeAsync(); }
            batch.Status = "failed";
            batch.Message = ex.GetType().Name + ": " + ex.Message;
            await db.SaveChangesAsync(ct);
            return new ImportApplyResult(batch.Id, "failed", 0, 0, 0, batch.ErrorRecords, batch.Message);
        }
    }

    private static bool IsImportable(string datasetCode) => datasetCode is
        "IND-GEO-STATES" or "IND-GEO-LOCAL" or "IND-PIN" or "GLOBAL-LANGUAGES" or "GLOBAL-UOM"
        or "IND-GST" or "IND-HSN-SAC" or "FIN-PAYMENT";

    private async Task<Context> LoadContextAsync(string datasetCode, CancellationToken ct)
    {
        var ctx = new Context();
        if (datasetCode is "IND-GEO-STATES" or "IND-GEO-LOCAL")
        {
            foreach (var s in await db.StateRegions.ToListAsync(ct))
            {
                ctx.StatesByCode[s.Code] = s;
                if (s.GstStateCode.Length > 0) ctx.StatesByGst[s.GstStateCode] = s;
            }
        }
        if (datasetCode == "IND-GEO-LOCAL")
        {
            foreach (var d in await db.Districts.ToListAsync(ct)) ctx.Districts[d.LgdCode] = d;
            foreach (var s in await db.SubDistricts.ToListAsync(ct)) ctx.SubDistricts[s.LgdCode] = s;
            foreach (var v in await db.Villages.ToListAsync(ct)) ctx.Villages[v.LgdCode] = v;
        }
        if (datasetCode == "IND-PIN")
            foreach (var o in await db.PostalOffices.Select(o => new { o.PinCode, o.OfficeName }).ToListAsync(ct))
                ctx.PostalOffices.Add(o.PinCode + "|" + o.OfficeName);
        if (datasetCode == "GLOBAL-LANGUAGES")
            foreach (var l in await db.Languages.ToListAsync(ct)) ctx.Languages[l.Code] = l;
        if (datasetCode == "GLOBAL-UOM")
        {
            foreach (var u in await db.UnitsOfMeasurement.ToListAsync(ct)) ctx.Units[u.Code] = u;
            foreach (var c in await db.UnitConversions.ToListAsync(ct))
                ctx.Conversions[ConversionKey(c.ProductId, c.FromUnitCode, c.ToUnitCode)] = c;
        }
        if (datasetCode == "FIN-PAYMENT")
        {
            foreach (var m in await db.PaymentMethods.ToListAsync(ct)) ctx.PaymentMethods[m.Code] = m;
            foreach (var t in await db.PaymentTerms.ToListAsync(ct)) ctx.PaymentTerms[t.Code] = t;
        }
        if (datasetCode == "IND-GST")
        {
            foreach (var t in await db.TaxTypes.ToListAsync(ct)) ctx.TaxTypes[t.Code] = t;
            foreach (var n in await db.GstNotifications.ToListAsync(ct)) ctx.Notifications[n.NotificationNumber] = n;
            foreach (var r in await db.GstTaxRates.ToListAsync(ct)) ctx.Rates[RateKey(r.Code, r.EffectiveFrom)] = r;
        }
        if (datasetCode == "IND-HSN-SAC")
            foreach (var h in await db.HsnSacCodes.ToListAsync(ct)) ctx.HsnSac[h.Kind + "|" + h.Code] = h;
        return ctx;
    }

    // ---------------------------------------------------------------- validation

    private static string? Validate(string datasetCode, Row row, Context ctx)
    {
        switch (datasetCode)
        {
            case "IND-GEO-STATES":
            {
                var state = FindState(row.Get("stateCode", "gstStateCode", "code"), ctx);
                if (state is null) return "Unknown state code";
                var lgd = row.Get("lgdCode");
                if (lgd.Length == 0) return "lgdCode is required";
                if (!ctx.Seen.Add("state|" + state.Code)) return "Duplicate state row in this file";
                return null;
            }
            case "IND-GEO-LOCAL":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                var lgd = row.Get("lgdCode");
                if (lgd.Length == 0) return "lgdCode is required";
                if (row.Get("name").Length == 0) return "name is required";
                if (!ctx.Seen.Add(type + "|" + lgd)) return "Duplicate lgdCode in this file";

                if (type == "district")
                {
                    if (FindState(row.Get("stateCode", "gstStateCode"), ctx) is null) return "Unknown parent stateCode";
                    ctx.PendingDistricts.Add(lgd);
                }
                else if (type == "subdistrict")
                {
                    if (!ctx.Districts.ContainsKey(row.Get("districtLgdCode")) &&
                        !ctx.PendingDistricts.Contains(row.Get("districtLgdCode")))
                        return "Unknown parent districtLgdCode";
                    ctx.PendingSubDistricts.Add(lgd);
                }
                else if (type == "village")
                {
                    if (!ctx.SubDistricts.ContainsKey(row.Get("subDistrictLgdCode")) &&
                        !ctx.PendingSubDistricts.Contains(row.Get("subDistrictLgdCode")))
                        return "Unknown parent subDistrictLgdCode";
                    var pin = row.Get("pinCode");
                    if (pin.Length > 0 && (pin.Length != 6 || !pin.All(char.IsAsciiDigit))) return "pinCode must be six digits";
                }
                else return "type must be district, subdistrict or village";
                return null;
            }
            case "IND-PIN":
            {
                var pin = row.Get("pinCode", "pincode");
                if (pin.Length != 6 || !pin.All(char.IsAsciiDigit)) return "pinCode must be six digits";
                if (row.Get("officeName").Length == 0) return "officeName is required";
                if (!ctx.Seen.Add(pin + "|" + row.Get("officeName"))) return "Duplicate pinCode/officeName in this file";
                return null;
            }
            case "GLOBAL-LANGUAGES":
            {
                var code = row.Get("code").ToLowerInvariant();
                if (code.Length is < 2 or > 10) return "code must be 2-10 characters";
                if (row.Get("name").Length == 0) return "name is required";
                if (!ctx.Seen.Add(code)) return "Duplicate language code in this file";
                return null;
            }
            case "GLOBAL-UOM":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                if (type == "unit")
                {
                    var code = row.Get("code").ToUpperInvariant();
                    if (code.Length == 0) return "code is required";
                    if (!ctx.Seen.Add("unit|" + code)) return "Duplicate unit code in this file";
                    return null;
                }
                if (type != "conversion") return "type must be unit or conversion";

                var from = row.Get("fromUnitCode").ToUpperInvariant();
                var to = row.Get("toUnitCode").ToUpperInvariant();
                if (!decimal.TryParse(row.Get("factor"), NumberStyles.Number, CultureInfo.InvariantCulture, out var factor) || factor <= 0)
                    return "factor must be a positive decimal";
                if (from.Length == 0 || to.Length == 0) return "fromUnitCode and toUnitCode are required";
                if (from == to) return "fromUnitCode and toUnitCode must differ";
                if (!ctx.Units.ContainsKey(from) || !ctx.Units.ContainsKey(to)) return "Both units must exist";
                var key = ConversionKey(null, from, to);
                if (!ctx.Seen.Add(key)) return "Duplicate conversion in this file";
                if (ctx.Conversions.ContainsKey(ConversionKey(null, to, from)))
                    return "An inverse conversion already exists; remove it before adding the opposite direction";
                return null;
            }
            case "FIN-PAYMENT":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                var code = row.Get("code").ToUpperInvariant();
                if (code.Length == 0) return "code is required";
                if (row.Get("name").Length == 0) return "name is required";
                if (!ctx.Seen.Add(type + "|" + code)) return "Duplicate code in this file";
                if (type is not ("method" or "term")) return "type must be method or term";
                if (type == "term" && row.Get("days").Length > 0 &&
                    (!int.TryParse(row.Get("days"), out var days) || days < 0)) return "days must be zero or positive";
                return null;
            }
            case "IND-GST":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                if (type == "rate")
                {
                    var code = row.Get("code");
                    if (code.Length == 0) return "code is required";
                    if (!decimal.TryParse(row.Get("rate"), NumberStyles.Number, CultureInfo.InvariantCulture, out var rate) || rate is < 0 or > 100)
                        return "rate must be between 0 and 100";
                    if (!DateTime.TryParse(row.Get("effectiveFrom"), CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        return "effectiveFrom is required";
                    if (row.Get("source").Length == 0) return "source is required for a statutory rate";
                    if (!ctx.Seen.Add("rate|" + code + "|" + row.Get("effectiveFrom"))) return "Duplicate rate version in this file";
                    return null;
                }
                if (type == "notification")
                {
                    if (row.Get("notificationNumber").Length == 0) return "notificationNumber is required";
                    if (!DateTime.TryParse(row.Get("notificationDate"), CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        return "notificationDate is required";
                    if (!DateTime.TryParse(row.Get("effectiveFrom"), CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                        return "effectiveFrom is required";
                    if (row.Get("sourceUrl").Length == 0) return "sourceUrl is required";
                    if (!ctx.Seen.Add("notification|" + row.Get("notificationNumber"))) return "Duplicate notification in this file";
                    return null;
                }
                if (type == "tax-type")
                {
                    var code = row.Get("code").ToUpperInvariant();
                    if (!ctx.Seen.Add("type|" + code)) return "Duplicate tax type in this file";
                    return code.Length == 0 || row.Get("name").Length == 0 ? "code and name are required" : null;
                }
                return "type must be rate, notification or tax-type";
            }
            case "IND-HSN-SAC":
            {
                var kind = row.Get("kind", "type").ToUpperInvariant();
                if (kind is not ("HSN" or "SAC")) return "kind must be HSN or SAC";
                var code = row.Get("code");
                if (code.Length == 0) return "code is required";
                if (row.Get("description").Length == 0) return "description is required";
                if (!ctx.Seen.Add(kind + "|" + code)) return "Duplicate classification in this file";
                return null;
            }
            default:
                return "Dataset does not accept imports";
        }
    }

    // ---------------------------------------------------------------- apply

    private enum Outcome { Inserted, Updated, Skipped }

    private static Outcome Apply(string datasetCode, Row row, Context ctx, AppDbContext db)
    {
        switch (datasetCode)
        {
            case "IND-GEO-STATES":
            {
                var state = FindState(row.Get("stateCode", "gstStateCode", "code"), ctx)!;
                var lgd = row.Get("lgdCode");
                if (state.LgdCode == lgd) return Outcome.Skipped;
                state.LgdCode = lgd;
                return Outcome.Updated;
            }
            case "IND-GEO-LOCAL":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                var lgd = row.Get("lgdCode");
                if (type == "district")
                {
                    var state = FindState(row.Get("stateCode", "gstStateCode"), ctx)!;
                    if (ctx.Districts.TryGetValue(lgd, out var existing))
                    {
                        existing.Name = row.Get("name");
                        existing.NameLocal = row.Get("nameLocal");
                        existing.StateRegionId = state.Id;
                        return Outcome.Updated;
                    }
                    var district = new District
                    {
                        StateRegionId = state.Id, LgdCode = lgd, Name = row.Get("name"),
                        NameLocal = row.Get("nameLocal"), IsActive = true
                    };
                    db.Districts.Add(district);
                    ctx.Districts[lgd] = district;
                    return Outcome.Inserted;
                }
                if (type == "subdistrict")
                {
                    var parent = ctx.Districts[row.Get("districtLgdCode")];
                    if (ctx.SubDistricts.TryGetValue(lgd, out var existing))
                    {
                        existing.Name = row.Get("name");
                        existing.NameLocal = row.Get("nameLocal");
                        existing.DistrictId = parent.Id;
                        return Outcome.Updated;
                    }
                    var sub = new SubDistrict
                    {
                        DistrictId = parent.Id, LgdCode = lgd, Name = row.Get("name"),
                        NameLocal = row.Get("nameLocal"), IsActive = true
                    };
                    db.SubDistricts.Add(sub);
                    ctx.SubDistricts[lgd] = sub;
                    return Outcome.Inserted;
                }
                {
                    var parent = ctx.SubDistricts[row.Get("subDistrictLgdCode")];
                    if (ctx.Villages.TryGetValue(lgd, out var existing))
                    {
                        existing.Name = row.Get("name");
                        existing.NameLocal = row.Get("nameLocal");
                        existing.PinCode = row.Get("pinCode");
                        existing.SubDistrictId = parent.Id;
                        return Outcome.Updated;
                    }
                    var village = new Village
                    {
                        SubDistrictId = parent.Id, LgdCode = lgd, Name = row.Get("name"),
                        NameLocal = row.Get("nameLocal"), PinCode = row.Get("pinCode"), IsActive = true
                    };
                    db.Villages.Add(village);
                    ctx.Villages[lgd] = village;
                    return Outcome.Inserted;
                }
            }
            case "IND-PIN":
            {
                var key = row.Get("pinCode", "pincode") + "|" + row.Get("officeName");
                if (!ctx.PostalOffices.Add(key)) return Outcome.Skipped;
                db.PostalOffices.Add(new PostalOffice
                {
                    PinCode = row.Get("pinCode", "pincode"), OfficeName = row.Get("officeName"),
                    OfficeType = row.Get("officeType"), DeliveryStatus = row.Get("deliveryStatus"),
                    CircleName = row.Get("circleName"), RegionName = row.Get("regionName"),
                    DivisionName = row.Get("divisionName"), DistrictName = row.Get("districtName"),
                    StateName = row.Get("stateName"), IsActive = true
                });
                return Outcome.Inserted;
            }
            case "GLOBAL-LANGUAGES":
            {
                var code = row.Get("code").ToLowerInvariant();
                if (ctx.Languages.TryGetValue(code, out var existing))
                {
                    existing.Name = row.Get("name");
                    existing.NativeName = row.Get("nativeName");
                    return Outcome.Updated;
                }
                var language = new Language
                {
                    Code = code, Name = row.Get("name"), NativeName = row.Get("nativeName"), IsActive = true
                };
                db.Languages.Add(language);
                ctx.Languages[code] = language;
                return Outcome.Inserted;
            }
            case "GLOBAL-UOM":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                if (type == "unit")
                {
                    var code = row.Get("code").ToUpperInvariant();
                    if (ctx.Units.TryGetValue(code, out var existing))
                    {
                        existing.Name = row.Get("name");
                        existing.Symbol = row.Get("symbol");
                        existing.GstUqcCode = row.Get("gstUqcCode").ToUpperInvariant();
                        return Outcome.Updated;
                    }
                    var unit = new UnitOfMeasurement
                    {
                        Code = code, Name = row.Get("name"), Symbol = row.Get("symbol"),
                        GstUqcCode = row.Get("gstUqcCode").ToUpperInvariant(),
                        Kind = row.Get("kind").Length == 0 ? "count" : row.Get("kind"), IsActive = true
                    };
                    db.UnitsOfMeasurement.Add(unit);
                    ctx.Units[code] = unit;
                    return Outcome.Inserted;
                }
                var from = row.Get("fromUnitCode").ToUpperInvariant();
                var to = row.Get("toUnitCode").ToUpperInvariant();
                var key = ConversionKey(null, from, to);
                if (ctx.Conversions.ContainsKey(key)) return Outcome.Skipped;
                var conversion = new UnitConversion
                {
                    FromUnitCode = from, ToUnitCode = to,
                    Factor = decimal.Parse(row.Get("factor"), NumberStyles.Number, CultureInfo.InvariantCulture),
                    IsActive = true
                };
                db.UnitConversions.Add(conversion);
                ctx.Conversions[key] = conversion;
                return Outcome.Inserted;
            }
            case "FIN-PAYMENT":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                var code = row.Get("code").ToUpperInvariant();
                if (type == "method")
                {
                    if (ctx.PaymentMethods.TryGetValue(code, out var existing))
                    {
                        existing.Name = row.Get("name");
                        return Outcome.Updated;
                    }
                    var method = new PaymentMethodDefinition { Code = code, Name = row.Get("name"), IsActive = true };
                    db.PaymentMethods.Add(method);
                    ctx.PaymentMethods[code] = method;
                    return Outcome.Inserted;
                }
                if (ctx.PaymentTerms.TryGetValue(code, out var term))
                {
                    term.Name = row.Get("name");
                    term.Days = ParseDays(row.Get("days"));
                    term.Kind = row.Get("kind").Length == 0 ? term.Kind : row.Get("kind").ToLowerInvariant();
                    return Outcome.Updated;
                }
                var created = new PaymentTermDefinition
                {
                    Code = code, Name = row.Get("name"), Days = ParseDays(row.Get("days")),
                    Kind = row.Get("kind").Length == 0 ? "net" : row.Get("kind").ToLowerInvariant(), IsActive = true
                };
                db.PaymentTerms.Add(created);
                ctx.PaymentTerms[code] = created;
                return Outcome.Inserted;
            }
            case "IND-GST":
            {
                var type = row.Get("type", "level").ToLowerInvariant();
                if (type == "tax-type")
                {
                    var code = row.Get("code").ToUpperInvariant();
                    if (ctx.TaxTypes.ContainsKey(code)) return Outcome.Skipped;
                    var taxType = new TaxType
                    {
                        Code = code, Name = row.Get("name"),
                        Kind = row.Get("kind").Length == 0 ? "component" : row.Get("kind"),
                        CountryCode = "IN", IsActive = true
                    };
                    db.TaxTypes.Add(taxType);
                    ctx.TaxTypes[code] = taxType;
                    return Outcome.Inserted;
                }
                if (type == "notification")
                {
                    var number = row.Get("notificationNumber");
                    if (ctx.Notifications.TryGetValue(number, out var existing))
                    {
                        existing.SourceUrl = row.Get("sourceUrl");
                        existing.VerificationStatus = "unverified";
                        return Outcome.Updated;
                    }
                    var notification = new GstNotification
                    {
                        NotificationNumber = number,
                        NotificationDate = ParseDate(row.Get("notificationDate")),
                        EffectiveFrom = ParseDate(row.Get("effectiveFrom")),
                        SourceUrl = row.Get("sourceUrl"),
                        SourceDocumentHash = row.Get("sourceDocumentHash"),
                        VerificationStatus = "unverified"
                    };
                    db.GstNotifications.Add(notification);
                    ctx.Notifications[number] = notification;
                    return Outcome.Inserted;
                }
                {
                    var code = row.Get("code");
                    var from = ParseDate(row.Get("effectiveFrom"));
                    var to = row.Get("effectiveTo").Length == 0 ? (DateTime?)null : ParseDate(row.Get("effectiveTo"));
                    var key = RateKey(code, from);
                    if (ctx.Rates.TryGetValue(key, out var existing))
                    {
                        existing.Rate = decimal.Parse(row.Get("rate"), NumberStyles.Number, CultureInfo.InvariantCulture);
                        existing.Source = row.Get("source");
                        existing.SourceReference = row.Get("sourceReference");
                        return Outcome.Updated;
                    }
                    // A later version closes the prior open-ended row; the old rate itself is untouched.
                    foreach (var prior in ctx.Rates.Values.Where(r => r.Code == code && r.EffectiveFrom < from && r.EffectiveTo is null))
                        prior.EffectiveTo = from.AddDays(-1);
                    var version = ctx.Rates.Values.Where(r => r.Code == code).Select(r => r.Version).DefaultIfEmpty(0).Max() + 1;
                    var rate = new GstTaxRate
                    {
                        Code = code, Description = row.Get("description"),
                        Rate = decimal.Parse(row.Get("rate"), NumberStyles.Number, CultureInfo.InvariantCulture),
                        EffectiveFrom = from, EffectiveTo = to,
                        Source = row.Get("source"), SourceReference = row.Get("sourceReference"),
                        PublishedAt = row.Get("publishedAt").Length == 0 ? null : ParseDate(row.Get("publishedAt")),
                        LastVerifiedAt = DateTime.UtcNow,
                        Status = row.Get("verified").Equals("true", StringComparison.OrdinalIgnoreCase) ? "verified" : "unverified",
                        Version = version, IsActive = true
                    };
                    db.GstTaxRates.Add(rate);
                    ctx.Rates[key] = rate;
                    return Outcome.Inserted;
                }
            }
            case "IND-HSN-SAC":
            {
                var kind = row.Get("kind", "type").ToUpperInvariant();
                var code = row.Get("code");
                var key = kind + "|" + code;
                if (ctx.HsnSac.TryGetValue(key, out var existing))
                {
                    existing.Description = row.Get("description");
                    existing.ParentCode = row.Get("parentCode");
                    existing.Source = row.Get("source");
                    return Outcome.Updated;
                }
                var hsn = new HsnSacCode
                {
                    Kind = kind, Code = code, ParentCode = row.Get("parentCode"),
                    Description = row.Get("description"), Source = row.Get("source"),
                    SourceReference = row.Get("sourceReference"),
                    EffectiveFrom = row.Get("effectiveFrom").Length == 0 ? null : ParseDate(row.Get("effectiveFrom")),
                    EffectiveTo = row.Get("effectiveTo").Length == 0 ? null : ParseDate(row.Get("effectiveTo")),
                    IsActive = true
                };
                db.HsnSacCodes.Add(hsn);
                ctx.HsnSac[key] = hsn;
                return Outcome.Inserted;
            }
            default:
                return Outcome.Skipped;
        }
    }

    private async Task<int> CountRecordsAsync(string datasetCode, CancellationToken ct) => datasetCode switch
    {
        "IND-GEO-STATES" => await db.StateRegions.CountAsync(ct),
        "IND-GEO-LOCAL" => await db.Districts.CountAsync(ct) + await db.SubDistricts.CountAsync(ct) + await db.Villages.CountAsync(ct),
        "IND-PIN" => await db.PostalOffices.CountAsync(ct),
        "GLOBAL-LANGUAGES" => await db.Languages.CountAsync(ct),
        "GLOBAL-UOM" => await db.UnitsOfMeasurement.CountAsync(ct) + await db.UnitConversions.CountAsync(ct),
        "IND-GST" => await db.TaxTypes.CountAsync(ct) + await db.GstNotifications.CountAsync(ct) + await db.GstTaxRates.CountAsync(ct),
        "IND-HSN-SAC" => await db.HsnSacCodes.CountAsync(ct),
        "FIN-PAYMENT" => await db.PaymentMethods.CountAsync(ct) + await db.PaymentTerms.CountAsync(ct),
        _ => 0
    };

    // ---------------------------------------------------------------- parsing

    private static List<Row> Parse(string content)
    {
        var trimmed = content.TrimStart('\uFEFF', ' ', '\r', '\n', '\t');
        if (trimmed.StartsWith('['))
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                throw new ArgumentException("JSON must be an array of objects");
            var rows = new List<Row>();
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException("Every JSON row must be an object");
                var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var property in item.EnumerateObject())
                    values[Normalize(property.Name)] = property.Value.ValueKind == JsonValueKind.String
                        ? property.Value.GetString() ?? string.Empty
                        : property.Value.ToString();
                rows.Add(new Row(values));
            }
            return rows;
        }
        return ParseCsv(trimmed);
    }

    private static List<Row> ParseCsv(string text)
    {
        var records = new List<List<string>>();
        var current = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var ch = text[i];
            if (inQuotes)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else inQuotes = false;
                }
                else field.Append(ch);
                continue;
            }
            if (ch == '"') { inQuotes = true; continue; }
            if (ch == ',') { current.Add(field.ToString()); field.Clear(); continue; }
            if (ch is '\r' or '\n')
            {
                if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                current.Add(field.ToString());
                field.Clear();
                if (current.Any(v => v.Trim().Length > 0)) records.Add(current);
                current = [];
                continue;
            }
            field.Append(ch);
        }
        current.Add(field.ToString());
        if (current.Any(v => v.Trim().Length > 0)) records.Add(current);
        if (records.Count < 2) throw new ArgumentException("The file needs a header row and at least one data row");

        var headers = records[0].Select(Normalize).ToArray();
        var rows = new List<Row>();
        foreach (var record in records.Skip(1))
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < headers.Length && i < record.Count; i++)
                values[headers[i]] = record[i].Trim();
            rows.Add(new Row(values));
        }
        return rows;
    }

    private static string Normalize(string key) =>
        new(key.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private static StateRegion? FindState(string code, Context ctx)
    {
        var trimmed = (code ?? string.Empty).Trim();
        if (trimmed.Length == 0) return null;
        if (ctx.StatesByCode.TryGetValue(trimmed, out var byCode)) return byCode;
        return ctx.StatesByGst.TryGetValue(trimmed, out var byGst) ? byGst : null;
    }

    private static string ConversionKey(Guid? productId, string from, string to) =>
        $"{productId?.ToString() ?? "global"}|{from.ToUpperInvariant()}|{to.ToUpperInvariant()}";

    private static string RateKey(string code, DateTime from) => code + "|" + from.Date.ToString("yyyy-MM-dd");

    private static DateTime ParseDate(string value) =>
        DateTime.Parse(value, CultureInfo.InvariantCulture, DateTimeStyles.None);

    private static int? ParseDays(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var days) ? days : null;

    private static ImportBatchDto ToDto(ImportBatch b) => new(
        b.Id, b.DatasetCode, b.SourceName, b.SourceVersion, b.SourceUrl, b.License,
        b.FileName, b.FileHash, b.Status, b.TotalRecords, b.ValidRecords, b.ErrorRecords,
        b.CreatedAtUtc, b.AppliedAtUtc, b.Message);
}
