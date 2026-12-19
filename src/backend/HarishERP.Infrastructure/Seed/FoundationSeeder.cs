using System.Text.Json;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Infrastructure.Seed;

// Idempotent, versioned reference-data seeding. Only missing business keys are inserted;
// existing rows are never overwritten, so user edits survive an upgrade.
public static class FoundationSeeder
{
    public const int ReferenceVersion = 2;
    public const int PlatformConfigVersion = 2;

    public sealed record Result(int Countries, int States, int Currencies, int Units,
        int PaymentMethods, int Lookups, int ConfigKeys, int Datasets,
        bool ReferenceChanged, bool ConfigChanged);

    public static async Task<Result> SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var referenceChanged = false;
        var configChanged = false;

        var referenceRun = await db.SeedHistory.FirstOrDefaultAsync(s => s.SeedName == "reference-data", ct);
        if (referenceRun is null || referenceRun.Version < ReferenceVersion)
        {
            await SeedReferenceAsync(db, ct);
            if (referenceRun is null)
                db.SeedHistory.Add(new SeedHistory { SeedName = "reference-data", Version = ReferenceVersion });
            else
            {
                referenceRun.Version = ReferenceVersion;
                referenceRun.AppliedAtUtc = DateTime.UtcNow;
            }
            referenceChanged = true;
        }

        var configRun = await db.SeedHistory.FirstOrDefaultAsync(s => s.SeedName == "platform-config", ct);
        if (configRun is null || configRun.Version < PlatformConfigVersion)
        {
            await SeedPlatformConfigAsync(db, ct);
            if (configRun is null)
                db.SeedHistory.Add(new SeedHistory { SeedName = "platform-config", Version = PlatformConfigVersion });
            else
            {
                configRun.Version = PlatformConfigVersion;
                configRun.AppliedAtUtc = DateTime.UtcNow;
            }
            configChanged = true;
        }

        if (referenceChanged || configChanged) await db.SaveChangesAsync(ct);

        return new Result(
            await db.Countries.CountAsync(ct),
            await db.StateRegions.CountAsync(ct),
            await db.Currencies.CountAsync(ct),
            await db.UnitsOfMeasurement.CountAsync(ct),
            await db.PaymentMethods.CountAsync(ct),
            await db.ReferenceLookups.CountAsync(ct),
            await db.ConfigurationEntries.CountAsync(e => e.Scope == ConfigurationScopes.Platform, ct),
            await db.ReferenceDatasets.CountAsync(ct),
            referenceChanged, configChanged);
    }

    private static async Task SeedReferenceAsync(AppDbContext db, CancellationToken ct)
    {
        var countryCodes = await db.Countries.Select(x => x.Code).ToListAsync(ct);
        foreach (var c in Countries.Where(c => !countryCodes.Contains(c.Code)))
            db.Countries.Add(new Country
            {
                Code = c.Code, Iso3 = c.Iso3, Name = c.Name,
                DialCode = c.Dial, CurrencyCode = c.Currency, IsActive = true
            });

        var stateKeys = await db.StateRegions.Select(x => x.CountryCode + "|" + x.Code).ToListAsync(ct);
        foreach (var s in States.Where(s => !stateKeys.Contains("IN|" + s.Code)))
            db.StateRegions.Add(new StateRegion
            {
                CountryCode = "IN", Code = s.Code, GstStateCode = s.Gst, Name = s.Name, Kind = s.Kind, IsActive = true
            });

        var currencyCodes = await db.Currencies.Select(x => x.Code).ToListAsync(ct);
        foreach (var c in Currencies.Where(c => !currencyCodes.Contains(c.Code)))
            db.Currencies.Add(new Currency
            {
                Code = c.Code, Name = c.Name, Symbol = c.Symbol, DecimalPrecision = c.Precision, IsActive = true
            });

        var unitCodes = await db.UnitsOfMeasurement.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var u in Units.Where(u => !unitCodes.Contains(u.Code)))
            db.UnitsOfMeasurement.Add(new UnitOfMeasurement { Code = u.Code, Name = u.Name, Kind = u.Kind, IsActive = true });

        var methodCodes = await db.PaymentMethods.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var m in PaymentMethods.Where(m => !methodCodes.Contains(m.Code)))
            db.PaymentMethods.Add(new PaymentMethodDefinition { Code = m.Code, Name = m.Name, IsActive = true });

        var lookupKeys = await db.ReferenceLookups.Where(x => x.TenantKey == null)
            .Select(x => x.Domain + "|" + x.Code).ToListAsync(ct);
        foreach (var l in Lookups.Where(l => !lookupKeys.Contains(l.Domain + "|" + l.Code)))
            db.ReferenceLookups.Add(new ReferenceLookup
            {
                Domain = l.Domain, Code = l.Code, Name = l.Name, SortOrder = l.Sort, IsActive = true
            });

        var datasetCodes = await db.ReferenceDatasets.Where(x => x.TenantKey == null)
            .Select(x => x.Code).ToListAsync(ct);
        foreach (var d in Datasets.Where(d => !datasetCodes.Contains(d.Code)))
            db.ReferenceDatasets.Add(new ReferenceDataset
            {
                Code = d.Code, Name = d.Name, OwnershipLevel = d.Ownership,
                SourceName = d.Source, SourceUrl = d.Url, License = d.License,
                RefreshCadence = d.Cadence, Status = d.Status, Notes = d.Notes
            });

        var languageCodes = await db.Languages.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var l in Languages.Where(l => !languageCodes.Contains(l.Code)))
            db.Languages.Add(new Language { Code = l.Code, Name = l.Name, NativeName = l.Native, IsActive = true });

        var zoneCodes = await db.TimeZones.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var z in TimeZones.Where(z => !zoneCodes.Contains(z.Code)))
            db.TimeZones.Add(new TimeZoneDefinition { Code = z.Code, Name = z.Name, IsActive = true });

        var termCodes = await db.PaymentTerms.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var t in PaymentTerms.Where(t => !termCodes.Contains(t.Code)))
            db.PaymentTerms.Add(new PaymentTermDefinition
            {
                Code = t.Code, Name = t.Name, Days = t.Days, Kind = t.Kind, IsActive = true
            });

        var taxTypeCodes = await db.TaxTypes.Where(x => x.TenantKey == null).Select(x => x.Code).ToListAsync(ct);
        foreach (var t in TaxTypes.Where(t => !taxTypeCodes.Contains(t.Code)))
            db.TaxTypes.Add(new TaxType { Code = t.Code, Name = t.Name, Kind = t.Kind, CountryCode = "IN", IsActive = true });
    }

    private static async Task SeedPlatformConfigAsync(AppDbContext db, CancellationToken ct)
    {
        var existing = await db.ConfigurationEntries
            .Where(e => e.Scope == ConfigurationScopes.Platform && e.TenantKey == null)
            .Select(e => e.Key).ToListAsync(ct);

        foreach (var (key, value) in PlatformDefaults.Where(p => !existing.Contains(p.Key)))
            db.ConfigurationEntries.Add(new ConfigurationEntry
            {
                TenantKey = null,
                Scope = ConfigurationScopes.Platform,
                ScopeRef = null,
                Key = key,
                ValueJson = JsonSerializer.Serialize(value),
                IsActive = true
            });
    }

    // Values are HarishERP product defaults, not statutory rules.
    private static readonly (string Key, object Value)[] PlatformDefaults =
    [
        ("localization.country", "IN"),
        ("localization.currency", "INR"),
        ("localization.dateFormat", "dd/MM/yyyy"),
        ("localization.timeZone", "Asia/Kolkata"),
        ("finance.fiscalYearStartMonth", 4),
        ("finance.decimalPrecision", 2),
        ("inventory.valuationMethod", "weighted-avg"),
        ("billing.invoicePrefix", "INV"),
        ("notifications.dueReminderHour", 9),
        // HR/payroll policies (mirror HarishERP.Api.Services.ErpPolicies keys).
        // Legacy toggles (inventory.allowNegativeStock, billing.requireGstinForTaxInvoice) are
        // intentionally not seeded: they are not enforced, and existing rows in older databases are ignored.
        ("hr.leave.maxConsecutiveDays", 30),
        ("hr.leave.minNoticeDays", 0),
        ("hr.leave.trackBalance", true),
        ("hr.leave.excludeWeekendsAndHolidays", true),
        ("hr.attendance.enforceLocks", true),
        ("hr.attendance.maxBackdateDays", 0),
        ("hr.advance.requireApprovedForRepayment", true),
        ("hr.advance.maxOutstandingPerEmployee", 2),
        ("hr.advance.maxPercentOfMonthlySalary", 0),
        ("payroll.requireSubmittedBeforeApproval", false)
    ];

    private static readonly (string Code, string Iso3, string Name, string Dial, string Currency)[] Countries =
    [
        ("IN", "IND", "India", "+91", "INR"),
        ("AE", "ARE", "United Arab Emirates", "+971", "AED"),
        ("AU", "AUS", "Australia", "+61", "AUD"),
        ("CA", "CAN", "Canada", "+1", "CAD"),
        ("DE", "DEU", "Germany", "+49", "EUR"),
        ("FR", "FRA", "France", "+33", "EUR"),
        ("GB", "GBR", "United Kingdom", "+44", "GBP"),
        ("JP", "JPN", "Japan", "+81", "JPY"),
        ("SG", "SGP", "Singapore", "+65", "SGD"),
        ("US", "USA", "United States", "+1", "USD")
    ];

    // GST state codes as published by the GST Council (01-38, plus 97/99).
    private static readonly (string Code, string Gst, string Name, string Kind)[] States =
    [
        ("AN", "35", "Andaman and Nicobar Islands", "union-territory"),
        ("AP", "37", "Andhra Pradesh", "state"),
        ("AR", "12", "Arunachal Pradesh", "state"),
        ("AS", "18", "Assam", "state"),
        ("BR", "10", "Bihar", "state"),
        ("CG", "22", "Chhattisgarh", "state"),
        ("CH", "04", "Chandigarh", "union-territory"),
        ("CJ", "99", "Centre Jurisdiction", "other"),
        ("DH", "26", "Dadra and Nagar Haveli and Daman and Diu", "union-territory"),
        ("DL", "07", "Delhi", "union-territory"),
        ("GA", "30", "Goa", "state"),
        ("GJ", "24", "Gujarat", "state"),
        ("HP", "02", "Himachal Pradesh", "state"),
        ("HR", "06", "Haryana", "state"),
        ("JH", "20", "Jharkhand", "state"),
        ("JK", "01", "Jammu and Kashmir", "union-territory"),
        ("KA", "29", "Karnataka", "state"),
        ("KL", "32", "Kerala", "state"),
        ("LA", "38", "Ladakh", "union-territory"),
        ("LD", "31", "Lakshadweep", "union-territory"),
        ("MH", "27", "Maharashtra", "state"),
        ("ML", "17", "Meghalaya", "state"),
        ("MN", "14", "Manipur", "state"),
        ("MP", "23", "Madhya Pradesh", "state"),
        ("MZ", "15", "Mizoram", "state"),
        ("NL", "13", "Nagaland", "state"),
        ("OD", "21", "Odisha", "state"),
        ("OT", "97", "Other Territory", "other"),
        ("PB", "03", "Punjab", "state"),
        ("PY", "34", "Puducherry", "union-territory"),
        ("RJ", "08", "Rajasthan", "state"),
        ("SK", "11", "Sikkim", "state"),
        ("TN", "33", "Tamil Nadu", "state"),
        ("TR", "16", "Tripura", "state"),
        ("TS", "36", "Telangana", "state"),
        ("UK", "05", "Uttarakhand", "state"),
        ("UP", "09", "Uttar Pradesh", "state"),
        ("WB", "19", "West Bengal", "state")
    ];

    private static readonly (string Code, string Name, string Symbol, int Precision)[] Currencies =
    [
        ("AED", "UAE Dirham", "د.إ", 2),
        ("AUD", "Australian Dollar", "A$", 2),
        ("CAD", "Canadian Dollar", "C$", 2),
        ("EUR", "Euro", "€", 2),
        ("GBP", "Pound Sterling", "£", 2),
        ("INR", "Indian Rupee", "₹", 2),
        ("JPY", "Japanese Yen", "¥", 0),
        ("SGD", "Singapore Dollar", "S$", 2),
        ("USD", "US Dollar", "$", 2)
    ];

    private static readonly (string Code, string Name, string Kind)[] Units =
    [
        ("NOS", "Numbers", "count"),
        ("PCS", "Pieces", "count"),
        ("DOZ", "Dozen", "count"),
        ("PAIR", "Pair", "count"),
        ("SET", "Set", "count"),
        ("BOX", "Box", "count"),
        ("PKT", "Packet", "count"),
        ("BAG", "Bag", "count"),
        ("KGS", "Kilogram", "weight"),
        ("GMS", "Gram", "weight"),
        ("TON", "Tonne", "weight"),
        ("LTR", "Litre", "volume"),
        ("ML", "Millilitre", "volume"),
        ("MTR", "Metre", "length"),
        ("CM", "Centimetre", "length"),
        ("SQF", "Square Foot", "area"),
        ("CBM", "Cubic Metre", "volume"),
        ("HRS", "Hours", "time"),
        ("DAY", "Days", "time")
    ];

    private static readonly (string Code, string Name)[] PaymentMethods =
    [
        ("CASH", "Cash"),
        ("UPI", "UPI"),
        ("BANK", "Bank Transfer"),
        ("NEFT", "NEFT"),
        ("RTGS", "RTGS"),
        ("CHEQUE", "Cheque"),
        ("DD", "Demand Draft"),
        ("CARD", "Card"),
        ("CREDIT", "Credit")
    ];

    private static readonly (string Domain, string Code, string Name, int Sort)[] Lookups =
    [
        ("address-type", "billing", "Billing", 1),
        ("address-type", "shipping", "Shipping", 2),
        ("address-type", "registered", "Registered", 3),
        ("address-type", "warehouse", "Warehouse", 4),
        ("contact-type", "primary", "Primary", 1),
        ("contact-type", "accounts", "Accounts", 2),
        ("contact-type", "sales", "Sales", 3),
        ("contact-type", "purchase", "Purchase", 4),
        ("contact-type", "support", "Support", 5),
        ("document-category", "invoice", "Sales Invoice", 1),
        ("document-category", "purchase", "Purchase", 2),
        ("document-category", "receipt", "Receipt", 3),
        ("document-category", "payment", "Payment", 4),
        ("document-category", "journal", "Journal", 5),
        ("document-category", "payroll", "Payroll", 6),
        ("document-category", "statutory", "Statutory", 7),
        ("lead-source", "walk-in", "Walk-in", 1),
        ("lead-source", "referral", "Referral", 2),
        ("lead-source", "online", "Online", 3),
        ("lead-source", "phone", "Phone", 4),
        ("lead-source", "exhibition", "Exhibition", 5),
        ("return-reason", "damaged", "Damaged", 1),
        ("return-reason", "wrong-item", "Wrong Item", 2),
        ("return-reason", "excess", "Excess Quantity", 3),
        ("return-reason", "quality", "Quality Issue", 4),
        ("return-reason", "other", "Other", 5),
        ("credit-terms", "advance", "Advance", 1),
        ("credit-terms", "net-7", "Net 7 Days", 2),
        ("credit-terms", "net-15", "Net 15 Days", 3),
        ("credit-terms", "net-30", "Net 30 Days", 4),
        ("credit-terms", "net-45", "Net 45 Days", 5),
        ("credit-terms", "net-60", "Net 60 Days", 6),
        ("dispatch-status", "pending", "Pending", 1),
        ("dispatch-status", "packed", "Packed", 2),
        ("dispatch-status", "dispatched", "Dispatched", 3),
        ("dispatch-status", "delivered", "Delivered", 4),
        ("dispatch-status", "returned", "Returned", 5),
        ("valuation-method", "fifo", "FIFO", 1),
        ("valuation-method", "lifo", "LIFO", 2),
        ("valuation-method", "weighted-avg", "Weighted Average", 3),
        ("batch-tracking", "none", "None", 1),
        ("batch-tracking", "batch", "Batch", 2),
        ("batch-tracking", "batch-expiry", "Batch + Expiry", 3),
        ("serial-tracking", "none", "None", 1),
        ("serial-tracking", "serial", "Serial Number", 2),
        ("employment-type", "permanent", "Permanent", 1),
        ("employment-type", "contract", "Contract", 2),
        ("employment-type", "probation", "Probation", 3),
        ("employment-type", "intern", "Intern", 4),
        ("attendance-status", "present", "Present", 1),
        ("attendance-status", "absent", "Absent", 2),
        ("attendance-status", "half-day", "Half Day", 3),
        ("attendance-status", "leave", "Leave", 4),
        ("attendance-status", "holiday", "Holiday", 5),
        ("attendance-status", "week-off", "Week Off", 6),
        ("exit-reason", "resignation", "Resignation", 1),
        ("exit-reason", "termination", "Termination", 2),
        ("exit-reason", "retirement", "Retirement", 3),
        ("exit-reason", "absconding", "Absconding", 4)
    ];

    // Thirteen dataset groups from the reference-data specification. Status is honest:
    // `seeded` means rows exist here, `pending-source` means only the import path is ready.
    private static readonly (string Code, string Name, string Ownership, string Source, string Url,
        string License, string Cadence, string Status, string Notes)[] Datasets =
    [
        ("IND-GEO-STATES", "States and Union Territories", "country",
            "LGD / OGD + GST Council state codes", "https://lgdirectory.gov.in/", "GODL-India (where applicable)",
            "monthly", "seeded",
            "38 state/UT rows with GST state codes are seeded from the published code list; LGD codes are filled by import."),
        ("IND-GEO-LOCAL", "Districts, subdistricts and villages", "country",
            "Local Government Directory (LGD)", "https://data.gov.in/catalog/local-government-directory-lgd",
            "GODL-India (where applicable)", "monthly", "pending-source",
            "Tables and importer are ready; no LGD rows are bundled or invented."),
        ("IND-PIN", "PIN codes and postal offices", "country",
            "India Post All India Pincode Directory", "https://data.gov.in/catalog/all-india-pincode-directory-through-webservice",
            "Check dataset license before import", "monthly", "pending-source",
            "One PIN can map to several offices; PinCode is intentionally non-unique."),
        ("GLOBAL-COUNTRIES", "Countries (ISO 3166-1)", "global",
            "ISO 3166-1", "https://www.iso.org/iso-3166-country-codes.html", "ISO code use is free; verify names",
            "quarterly", "seeded", "10-country starter set; ISO names/licensing should be reviewed before expanding."),
        ("GLOBAL-CURRENCIES", "Currencies (ISO 4217)", "global",
            "ISO 4217", "https://www.iso.org/iso-4217-currency-codes.html", "ISO code use is free; verify names",
            "monthly", "seeded", "9-currency starter set with decimal precision."),
        ("GLOBAL-LANGUAGES", "Languages (ISO 639)", "global",
            "ISO 639", "https://www.iso.org/iso-639-language-codes.html", "ISO code use is free; verify names",
            "quarterly", "seeded", "Common Indian and business languages; extend by import."),
        ("GLOBAL-UOM", "Units, conversions and GST UQC", "global",
            "UN/CEFACT Rec 20 + GST UQC", "https://unece.org/trade/documents/2021/06/uncefact-rec20-0",
            "Review UN/CEFACT redistribution terms", "quarterly", "seeded",
            "Base units seeded; conversions and GST UQC mappings are imported or tenant-defined."),
        ("IND-GST", "GST types, notifications and effective rates", "country",
            "CBIC / GST Council notifications", "https://cbic-gst.gov.in/", "Official public statutory publications",
            "daily notification check", "seeded",
            "Tax types/treatments are seeded labels. No rate or notification is seeded; both require source-backed import and approval."),
        ("IND-HSN-SAC", "HSN and SAC classification catalog", "country",
            "CBIC / GSTN published catalogs", "https://www.gstn.org.in/", "Official public classification files",
            "monthly", "pending-source", "Classifications are stored separately from rates; no catalog rows are bundled."),
        ("FIN-PAYMENT", "Payment methods and payment terms", "industry",
            "HarishERP baseline", "", "HarishERP product defaults", "on demand", "seeded",
            "Methods are seeded lookups; terms are seeded definitions. Tenants may add their own."),
        ("FIN-ACCOUNTING", "Financial year and accounting defaults", "industry",
            "ICAI / MCA guidance + HarishERP defaults", "https://www.icai.org/", "Review ICAI/MCA publication terms",
            "annual", "template", "April-March defaults and voucher types are configuration templates, not statutory rates."),
        ("INV-CATEGORIES", "Product and inventory categories", "industry",
            "GS1 / BIS / FSSAI + HarishERP templates", "https://www.gs1india.org/", "Review source terms per template",
            "on demand", "template", "Suggested category trees are ERP templates, not a government taxonomy."),
        ("HR-DOC-DEFAULTS", "HRMS, payroll and document defaults", "industry",
            "Labour/EPFO/ESIC guidance + HarishERP defaults", "https://www.epfindia.gov.in/", "Official public rules; verify before publishing",
            "quarterly", "template", "Classifications are seeded lookups; statutory rates/thresholds are not.")
    ];

    private static readonly (string Code, string Name, string Native)[] Languages =
    [
        ("en", "English", "English"),
        ("hi", "Hindi", "हिन्दी"),
        ("mr", "Marathi", "मराठी"),
        ("gu", "Gujarati", "ગુજરાતી"),
        ("ta", "Tamil", "தமிழ்"),
        ("te", "Telugu", "తెలుగు"),
        ("kn", "Kannada", "ಕನ್ನಡ"),
        ("ml", "Malayalam", "മലയാളം"),
        ("bn", "Bengali", "বাংলা"),
        ("pa", "Punjabi", "ਪੰਜਾਬੀ"),
        ("or", "Odia", "ଓଡ଼ିଆ"),
        ("ur", "Urdu", "اردو"),
        ("as", "Assamese", "অসমীয়া"),
        ("sa", "Sanskrit", "संस्कृतम्")
    ];

    private static readonly (string Code, string Name)[] TimeZones =
    [
        ("Asia/Kolkata", "India Standard Time (Asia/Kolkata)"),
        ("UTC", "Coordinated Universal Time"),
        ("Asia/Dubai", "Gulf Standard Time"),
        ("Asia/Singapore", "Singapore Time"),
        ("Europe/London", "London"),
        ("Europe/Berlin", "Central European Time"),
        ("America/New_York", "US Eastern Time"),
        ("America/Los_Angeles", "US Pacific Time"),
        ("Australia/Sydney", "Sydney"),
        ("Asia/Tokyo", "Japan Standard Time")
    ];

    private static readonly (string Code, string Name, int? Days, string Kind)[] PaymentTerms =
    [
        ("IMMEDIATE", "Immediate", 0, "net"),
        ("NET7", "Net 7 Days", 7, "net"),
        ("NET15", "Net 15 Days", 15, "net"),
        ("NET30", "Net 30 Days", 30, "net"),
        ("NET45", "Net 45 Days", 45, "net"),
        ("NET60", "Net 60 Days", 60, "net"),
        ("ADVANCE", "Advance Payment", null, "advance"),
        ("PARTIAL-ADVANCE", "Partial Advance", null, "advance"),
        ("MILESTONE", "Milestone Based", null, "milestone"),
        ("CUSTOM", "Custom Credit Terms", null, "custom")
    ];

    // Classification labels only. Rates and notification-backed schedules are never seeded.
    private static readonly (string Code, string Name, string Kind)[] TaxTypes =
    [
        ("CGST", "Central GST", "component"),
        ("SGST", "State GST", "component"),
        ("IGST", "Integrated GST", "component"),
        ("UTGST", "Union Territory GST", "component"),
        ("CESS", "Compensation Cess", "component"),
        ("EXEMPT", "Exempt Supply", "treatment"),
        ("NIL", "Nil-rated Supply", "treatment"),
        ("NON-GST", "Non-GST Supply", "treatment"),
        ("RCM", "Reverse Charge Mechanism", "treatment"),
        ("COMPOSITION", "Composition Scheme", "treatment"),
        ("ZERO-RATED", "Zero-rated Supply", "treatment")
    ];
}
