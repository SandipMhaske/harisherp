using HarishERP.Application.Abstractions;
using HarishERP.Domain.Common;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace HarishERP.Infrastructure.Persistence;

public sealed class AppDbContext : IdentityDbContext<ApplicationUser>, IUnitOfWork
{
    private static readonly HashSet<Type> SilentEntities = new() { typeof(JournalLine) };

    private readonly IEntityChangeSink _changes;
    private readonly string? _tenantKey;
    private readonly string? _branchId;
    private readonly bool _sharedTenant;

    public AppDbContext(DbContextOptions<AppDbContext> options, IEntityChangeSink? changes = null,
        ITenantContext? tenant = null) : base(options)
    {
        _changes = changes ?? new NullEntityChangeSink();
        _tenantKey = tenant?.TenantKey;
        _branchId = tenant?.BranchId;
        _sharedTenant = tenant?.SharedDatabase ?? false;
    }

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<RecoveryCode> RecoveryCodes => Set<RecoveryCode>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<PurchaseItem> PurchaseItems => Set<PurchaseItem>();
    public DbSet<PurchasePayment> PurchasePayments => Set<PurchasePayment>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderItem> PurchaseOrderItems => Set<PurchaseOrderItem>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<InvoicePayment> InvoicePayments => Set<InvoicePayment>();
    public DbSet<Receipt> Receipts => Set<Receipt>();
    public DbSet<ReceiptCommand> ReceiptCommands => Set<ReceiptCommand>();
    public DbSet<FinancialCommand> FinancialCommands => Set<FinancialCommand>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<SalesOrder> SalesOrders => Set<SalesOrder>();
    public DbSet<SalesOrderItem> SalesOrderItems => Set<SalesOrderItem>();
    public DbSet<ReturnOrder> ReturnOrders => Set<ReturnOrder>();
    public DbSet<ReturnOrderItem> ReturnOrderItems => Set<ReturnOrderItem>();
    public DbSet<DeliveryPerson> DeliveryPersons => Set<DeliveryPerson>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();
    public DbSet<ApplicationSetting> ApplicationSettings => Set<ApplicationSetting>();
    public DbSet<Template> Templates => Set<Template>();
    public DbSet<StockMove> StockMoves => Set<StockMove>();
    public DbSet<ProductBatch> ProductBatches => Set<ProductBatch>();
    public DbSet<ProductSerial> ProductSerials => Set<ProductSerial>();
    public DbSet<PricingScheme> PricingSchemes => Set<PricingScheme>();
    public DbSet<InventoryCostLayer> InventoryCostLayers => Set<InventoryCostLayer>();
    public DbSet<TaxRuleSet> TaxRuleSets => Set<TaxRuleSet>();
    public DbSet<Bom> Boms => Set<Bom>();
    public DbSet<BomItem> BomItems => Set<BomItem>();
    public DbSet<WorkOrder> WorkOrders => Set<WorkOrder>();
    public DbSet<WorkOrderOperation> WorkOrderOperations => Set<WorkOrderOperation>();
    public DbSet<SubcontractOrder> SubcontractOrders => Set<SubcontractOrder>();
    public DbSet<CrmLead> CrmLeads => Set<CrmLead>();
    public DbSet<CrmOpportunity> CrmOpportunities => Set<CrmOpportunity>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectTask> ProjectTasks => Set<ProjectTask>();
    public DbSet<TimesheetEntry> TimesheetEntries => Set<TimesheetEntry>();
    public DbSet<Godown> Godowns => Set<Godown>();
    public DbSet<GodownStock> GodownStocks => Set<GodownStock>();
    public DbSet<Branch> Branches => Set<Branch>();
    public DbSet<Department> Departments => Set<Department>();
    public DbSet<Designation> Designations => Set<Designation>();
    public DbSet<Shift> Shifts => Set<Shift>();
    public DbSet<Holiday> Holidays => Set<Holiday>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<LeaveType> LeaveTypes => Set<LeaveType>();
    public DbSet<LeaveRequest> LeaveRequests => Set<LeaveRequest>();
    public DbSet<LeaveBalance> LeaveBalances => Set<LeaveBalance>();
    public DbSet<SalaryComponent> SalaryComponents => Set<SalaryComponent>();
    public DbSet<SalaryStructure> SalaryStructures => Set<SalaryStructure>();
    public DbSet<StatutoryRule> StatutoryRules => Set<StatutoryRule>();
    public DbSet<PayrollPeriod> PayrollPeriods => Set<PayrollPeriod>();
    public DbSet<PayrollRun> PayrollRuns => Set<PayrollRun>();
    public DbSet<Payslip> Payslips => Set<Payslip>();
    public DbSet<Advance> Advances => Set<Advance>();
    public DbSet<SalaryPayment> SalaryPayments => Set<SalaryPayment>();
    public DbSet<PayrollSettlement> PayrollSettlements => Set<PayrollSettlement>();
    public DbSet<AttendanceLock> AttendanceLocks => Set<AttendanceLock>();
    public DbSet<RecurringInvoice> RecurringInvoices => Set<RecurringInvoice>();

    public DbSet<JournalEntry> JournalEntries => Set<JournalEntry>();

    public DbSet<JournalLine> JournalLines => Set<JournalLine>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<PushSubscription> PushSubscriptions => Set<PushSubscription>();
    public DbSet<Attachment> Attachments => Set<Attachment>();

    // SFA (tenant-scoped via BaseEntity.TenantKey filter)
    public DbSet<SalesmanAssignment> SalesmanAssignments => Set<SalesmanAssignment>();
    public DbSet<SalesTerritory> SalesTerritories => Set<SalesTerritory>();
    public DbSet<SalesRoute> SalesRoutes => Set<SalesRoute>();
    public DbSet<SalesRouteStop> SalesRouteStops => Set<SalesRouteStop>();
    public DbSet<SalesmanCustomerAssignment> SalesmanCustomerAssignments => Set<SalesmanCustomerAssignment>();
    public DbSet<CustomerVisit> CustomerVisits => Set<CustomerVisit>();
    public DbSet<SalesTarget> SalesTargets => Set<SalesTarget>();
    public DbSet<SalesLead> SalesLeads => Set<SalesLead>();
    public DbSet<SalesmanDevice> SalesmanDevices => Set<SalesmanDevice>();
    public DbSet<MobileSyncOperation> MobileSyncOperations => Set<MobileSyncOperation>();
    public DbSet<SalesmanAttendancePunch> SalesmanAttendancePunches => Set<SalesmanAttendancePunch>();
    public DbSet<SalesIssue> SalesIssues => Set<SalesIssue>();
    public DbSet<TenantSfaConfiguration> TenantSfaConfigurations => Set<TenantSfaConfiguration>();

    // ERP foundation: global reference data, statutory reference data, masters and scoped config.
    public DbSet<Country> Countries => Set<Country>();
    public DbSet<StateRegion> StateRegions => Set<StateRegion>();
    public DbSet<Currency> Currencies => Set<Currency>();
    public DbSet<UnitOfMeasurement> UnitsOfMeasurement => Set<UnitOfMeasurement>();
    public DbSet<PaymentMethodDefinition> PaymentMethods => Set<PaymentMethodDefinition>();
    public DbSet<ReferenceLookup> ReferenceLookups => Set<ReferenceLookup>();
    public DbSet<GstTaxRate> GstTaxRates => Set<GstTaxRate>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<LedgerAccount> LedgerAccounts => Set<LedgerAccount>();
    public DbSet<ConfigurationEntry> ConfigurationEntries => Set<ConfigurationEntry>();
    public DbSet<ConfigurationHistory> ConfigurationHistory => Set<ConfigurationHistory>();
    public DbSet<SeedHistory> SeedHistory => Set<SeedHistory>();

    // India reference-data package.
    public DbSet<ReferenceDataset> ReferenceDatasets => Set<ReferenceDataset>();
    public DbSet<Language> Languages => Set<Language>();
    public DbSet<TimeZoneDefinition> TimeZones => Set<TimeZoneDefinition>();
    public DbSet<District> Districts => Set<District>();
    public DbSet<SubDistrict> SubDistricts => Set<SubDistrict>();
    public DbSet<Village> Villages => Set<Village>();
    public DbSet<PostalOffice> PostalOffices => Set<PostalOffice>();
    public DbSet<UnitConversion> UnitConversions => Set<UnitConversion>();
    public DbSet<PaymentTermDefinition> PaymentTerms => Set<PaymentTermDefinition>();
    public DbSet<TaxType> TaxTypes => Set<TaxType>();
    public DbSet<HsnSacCode> HsnSacCodes => Set<HsnSacCode>();
    public DbSet<GstNotification> GstNotifications => Set<GstNotification>();
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ImportStagedRow> ImportStagedRows => Set<ImportStagedRow>();
    public DbSet<ReferenceDataVersion> ReferenceDataVersions => Set<ReferenceDataVersion>();

    // Read by the query filters. EF parameterises a context member access, so one cached
    // model works for every context instance (the previous constant baked the first tenant).
    public string? FilterTenantKey => _tenantKey;
    public bool SharedTenantIsolation => _sharedTenant;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Invoice>(e =>
        {
            e.HasQueryFilter(i => !i.IsTrashed && (i.TenantKey == FilterTenantKey || (!SharedTenantIsolation && i.TenantKey == null)));
            e.HasIndex(i => i.InvoiceNumber).IsUnique().HasFilter("[IsTrashed] = 0");
        });
        modelBuilder.Entity<PurchasePayment>().HasQueryFilter(p => p.Purchase.TenantKey == FilterTenantKey || (!SharedTenantIsolation && p.Purchase.TenantKey == null));
        modelBuilder.Entity<Receipt>().HasIndex(r => r.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        modelBuilder.Entity<InvoicePayment>().HasIndex(p => p.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        modelBuilder.Entity<DeliveryPerson>().HasIndex(p => p.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        modelBuilder.Entity<Delivery>().HasIndex(d => d.LegacyId).IsUnique().HasFilter("[LegacyId] IS NOT NULL");
        modelBuilder.Entity<ReceiptCommand>(e =>
        {
            e.Property(c => c.KeyHash).HasMaxLength(64);
            e.HasIndex(c => c.KeyHash).IsUnique();
        });
        modelBuilder.Entity<FinancialCommand>(e =>
        {
            e.Property(c => c.KeyHash).HasMaxLength(64);
            e.HasIndex(c => c.KeyHash).IsUnique();
        });
        modelBuilder.Entity<ProductSerial>(e =>
        {
            e.Property(x => x.SerialNumber).HasMaxLength(100);
            e.Property(x => x.Status).HasMaxLength(30);
            e.HasIndex(x => new { x.ProductId, x.SerialNumber }).IsUnique();
        });
        modelBuilder.Entity<PricingScheme>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.SchemeType).HasMaxLength(40);
        });
        modelBuilder.Entity<InventoryCostLayer>(e =>
        {
            e.Property(x => x.SourceType).HasMaxLength(40);
            e.Property(x => x.SourceRef).HasMaxLength(120);
            e.HasIndex(x => new { x.ProductId, x.ReceivedOn });
        });
        modelBuilder.Entity<TaxRuleSet>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(60);
            e.Property(x => x.Name).HasMaxLength(120);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<Notification>(e =>
        {
            e.Property(n => n.Kind).HasMaxLength(40);
            e.Property(n => n.DedupeKey).HasMaxLength(200);
            e.Property(n => n.Title).HasMaxLength(200);
            e.Property(n => n.Url).HasMaxLength(300);
            e.HasIndex(n => n.DedupeKey).IsUnique();
            e.HasIndex(n => n.SentAtUtc);
        });
        modelBuilder.Entity<PushSubscription>(e =>
        {
            e.Property(s => s.UserId).HasMaxLength(450);
            e.Property(s => s.EndpointHash).HasMaxLength(64);
            e.Property(s => s.UserAgent).HasMaxLength(300);
            e.HasIndex(s => s.EndpointHash).IsUnique();
            e.HasIndex(s => s.UserId);
        });
        modelBuilder.Entity<Attachment>(e =>
        {
            e.Property(a => a.OwnerType).HasMaxLength(20);
            e.Property(a => a.FileName).HasMaxLength(260);
            e.Property(a => a.ContentType).HasMaxLength(100);
            e.Property(a => a.StoredName).HasMaxLength(80);
            // One file per document; GUID owner ids make the type+id pair unique across tenants.
            e.HasIndex(a => new { a.OwnerType, a.OwnerId }).IsUnique();
        });

        modelBuilder.Entity<SalesmanAssignment>(e =>
        {
            Foundation<SalesmanAssignment>();
            e.Property(x => x.SalesmanCode).HasMaxLength(40);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasIndex(x => new { x.TenantKey, x.EmployeeId, x.EffectiveFrom });
        });
        modelBuilder.Entity<SalesTerritory>(e =>
        {
            Foundation<SalesTerritory>();
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(160);
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique().HasFilter("[Code] <> ''");
        });
        modelBuilder.Entity<SalesRoute>(e =>
        {
            Foundation<SalesRoute>();
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.VisitFrequency).HasMaxLength(20);
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique().HasFilter("[Code] <> ''");
            e.HasMany(x => x.Stops).WithOne().HasForeignKey(x => x.SalesRouteId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<SalesRouteStop>(e =>
        {
            e.HasIndex(x => new { x.SalesRouteId, x.ClientId, x.Sequence });
        });
        modelBuilder.Entity<SalesmanCustomerAssignment>(e =>
        {
            Foundation<SalesmanCustomerAssignment>();
            e.HasIndex(x => new { x.TenantKey, x.SalesmanAssignmentId, x.ClientId, x.EffectiveFrom });
        });
        modelBuilder.Entity<CustomerVisit>(e =>
        {
            Foundation<CustomerVisit>();
            e.Property(x => x.Status).HasMaxLength(30);
            e.HasIndex(x => new { x.TenantKey, x.SalesmanAssignmentId, x.PlannedAt });
            e.HasIndex(x => new { x.TenantKey, x.ClientId, x.PlannedAt });
        });
        modelBuilder.Entity<SalesTarget>(e =>
        {
            Foundation<SalesTarget>();
            e.Property(x => x.PeriodType).HasMaxLength(20);
            e.HasIndex(x => new { x.TenantKey, x.SalesmanAssignmentId, x.PeriodStart, x.PeriodType });
        });
        modelBuilder.Entity<SalesLead>(e =>
        {
            Foundation<SalesLead>();
            e.Property(x => x.Status).HasMaxLength(20);
            e.Property(x => x.Gstin).HasMaxLength(15);
            e.HasIndex(x => new { x.TenantKey, x.Status, x.CreatedAtUtc });
        });
        modelBuilder.Entity<SalesmanDevice>(e =>
        {
            Foundation<SalesmanDevice>();
            e.Property(x => x.DeviceId).HasMaxLength(120);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.HasIndex(x => new { x.TenantKey, x.DeviceId }).IsUnique().HasFilter("[DeviceId] <> ''");
        });
        modelBuilder.Entity<MobileSyncOperation>(e =>
        {
            Foundation<MobileSyncOperation>();
            e.Property(x => x.OperationId).HasMaxLength(120);
            e.Property(x => x.DeviceId).HasMaxLength(120);
            e.Property(x => x.UserId).HasMaxLength(450);
            e.Property(x => x.EntityType).HasMaxLength(40);
            e.Property(x => x.EntityId).HasMaxLength(120);
            e.Property(x => x.OperationType).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasIndex(x => new { x.TenantKey, x.OperationId }).IsUnique().HasFilter("[OperationId] <> ''");
        });
                modelBuilder.Entity<SalesmanAttendancePunch>(e =>
        {
            Foundation<SalesmanAttendancePunch>();
            e.Property(x => x.StartLat).HasMaxLength(50);
            e.Property(x => x.StartLng).HasMaxLength(50);
            e.Property(x => x.EndLat).HasMaxLength(50);
            e.Property(x => x.EndLng).HasMaxLength(50);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => new { x.TenantKey, x.SalesmanAssignmentId, x.Day });
        });
modelBuilder.Entity<SalesIssue>(e =>
        {
            Foundation<SalesIssue>();
            e.Property(x => x.Type).HasMaxLength(40);
            e.Property(x => x.Subject).HasMaxLength(200);
            e.Property(x => x.Status).HasMaxLength(30);
            e.HasIndex(x => new { x.TenantKey, x.SalesmanAssignmentId, x.Status });
        });
        modelBuilder.Entity<TenantSfaConfiguration>(e =>
        {
            Foundation<TenantSfaConfiguration>();
            e.HasIndex(x => x.TenantKey).IsUnique().HasFilter("[TenantKey] IS NOT NULL");
        });

        // TenantKey is a short code on the new tables so composite unique indexes are possible
        // (SQL Server cannot index the inherited nvarchar(max) column).
        void Foundation<T>() where T : BaseEntity =>
            modelBuilder.Entity<T>().Property(x => x.TenantKey).HasMaxLength(100);

        modelBuilder.Entity<Country>(e =>
        {
            Foundation<Country>();
            e.Property(x => x.Code).HasMaxLength(2);
            e.Property(x => x.Iso3).HasMaxLength(3);
            e.Property(x => x.DialCode).HasMaxLength(8);
            e.Property(x => x.CurrencyCode).HasMaxLength(3);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<StateRegion>(e =>
        {
            Foundation<StateRegion>();
            e.Property(x => x.CountryCode).HasMaxLength(2);
            e.Property(x => x.Code).HasMaxLength(8);
            e.Property(x => x.GstStateCode).HasMaxLength(2);
            e.HasIndex(x => new { x.CountryCode, x.Code }).IsUnique();
            e.HasIndex(x => new { x.CountryCode, x.GstStateCode }).IsUnique();
        });
        modelBuilder.Entity<Currency>(e =>
        {
            Foundation<Currency>();
            e.Property(x => x.Code).HasMaxLength(3);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<UnitOfMeasurement>(e =>
        {
            Foundation<UnitOfMeasurement>();
            e.Property(x => x.Code).HasMaxLength(16);
            e.Property(x => x.Name).HasMaxLength(160);
            // Platform rows and tenant rows each keep their own code uniqueness, so a tenant
            // can add or shadow a unit without forking the global list.
            e.HasIndex(x => x.Code).IsUnique().HasFilter("[TenantKey] IS NULL AND [Code] <> ''");
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique()
                .HasFilter("[TenantKey] IS NOT NULL AND [Code] <> ''");
        });
        modelBuilder.Entity<PaymentMethodDefinition>(e =>
        {
            Foundation<PaymentMethodDefinition>();
            e.Property(x => x.Code).HasMaxLength(24);
            e.Property(x => x.Name).HasMaxLength(120);
            e.HasIndex(x => x.Code).IsUnique().HasFilter("[TenantKey] IS NULL AND [Code] <> ''");
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique()
                .HasFilter("[TenantKey] IS NOT NULL AND [Code] <> ''");
        });
        modelBuilder.Entity<ReferenceLookup>(e =>
        {
            Foundation<ReferenceLookup>();
            e.Property(x => x.Domain).HasMaxLength(40);
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(160);
            e.HasIndex(x => new { x.Domain, x.Code }).IsUnique()
                .HasFilter("[TenantKey] IS NULL AND [Code] <> ''");
            e.HasIndex(x => new { x.TenantKey, x.Domain, x.Code }).IsUnique()
                .HasFilter("[TenantKey] IS NOT NULL AND [Code] <> ''");
        });
        modelBuilder.Entity<GstTaxRate>(e =>
        {
            Foundation<GstTaxRate>();
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Source).HasMaxLength(200);
            e.Property(x => x.SourceReference).HasMaxLength(300);
            e.Property(x => x.Status).HasMaxLength(20);
            // Append-only by effective date, per tenant. Explicit filter keeps the unique index
            // active in single-tenant mode, where TenantKey is null.
            e.HasIndex(x => new { x.TenantKey, x.Code, x.EffectiveFrom }).IsUnique().HasFilter("[Code] <> ''");
        });
        modelBuilder.Entity<Supplier>(e =>
        {
            Foundation<Supplier>();
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.Gstin).HasMaxLength(15);
            e.Property(x => x.Pan).HasMaxLength(10);
            // Filtered so suppliers without a GSTIN do not collide.
            e.HasIndex(x => new { x.TenantKey, x.Gstin }).IsUnique().HasFilter("[Gstin] <> ''");
        });
        modelBuilder.Entity<LedgerAccount>(e =>
        {
            Foundation<LedgerAccount>();
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.Type).HasMaxLength(20);
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique().HasFilter("[Code] <> ''");
        });
        modelBuilder.Entity<ConfigurationEntry>(e =>
        {
            Foundation<ConfigurationEntry>();
            e.Property(x => x.Scope).HasMaxLength(20);
            e.Property(x => x.ScopeRef).HasMaxLength(100);
            e.Property(x => x.Key).HasMaxLength(160);
            e.HasIndex(x => new { x.TenantKey, x.Scope, x.ScopeRef, x.Key }).IsUnique().HasFilter("[Key] <> ''");
            e.HasIndex(x => x.Key);
        });
        modelBuilder.Entity<ConfigurationHistory>(e =>
        {
            Foundation<ConfigurationHistory>();
            e.Property(x => x.Scope).HasMaxLength(20);
            e.Property(x => x.Key).HasMaxLength(160);
            e.HasIndex(x => x.ChangedAtUtc);
        });
        modelBuilder.Entity<SeedHistory>(e =>
        {
            Foundation<SeedHistory>();
            e.Property(x => x.SeedName).HasMaxLength(120);
            e.HasIndex(x => x.SeedName).IsUnique();
        });

        modelBuilder.Entity<ReferenceDataset>(e =>
        {
            Foundation<ReferenceDataset>();
            e.Property(x => x.Code).HasMaxLength(40);
            e.Property(x => x.Name).HasMaxLength(160);
            e.Property(x => x.OwnershipLevel).HasMaxLength(20);
            e.Property(x => x.Status).HasMaxLength(30);
            e.Property(x => x.License).HasMaxLength(200);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<Language>(e =>
        {
            Foundation<Language>();
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<TimeZoneDefinition>(e =>
        {
            Foundation<TimeZoneDefinition>();
            e.Property(x => x.Code).HasMaxLength(60);
            e.Property(x => x.Name).HasMaxLength(100);
            e.HasIndex(x => x.Code).IsUnique();
        });
        modelBuilder.Entity<District>(e =>
        {
            Foundation<District>();
            e.Property(x => x.LgdCode).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(150);
            e.HasIndex(x => x.LgdCode).IsUnique().HasFilter("[LgdCode] <> ''");
            e.HasIndex(x => new { x.StateRegionId, x.Name });
        });
        modelBuilder.Entity<SubDistrict>(e =>
        {
            Foundation<SubDistrict>();
            e.Property(x => x.LgdCode).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(150);
            e.HasIndex(x => x.LgdCode).IsUnique().HasFilter("[LgdCode] <> ''");
            e.HasIndex(x => x.DistrictId);
        });
        modelBuilder.Entity<Village>(e =>
        {
            Foundation<Village>();
            e.Property(x => x.LgdCode).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.PinCode).HasMaxLength(6);
            e.HasIndex(x => x.LgdCode).IsUnique().HasFilter("[LgdCode] <> ''");
            e.HasIndex(x => x.SubDistrictId);
            e.HasIndex(x => x.PinCode);
        });
        modelBuilder.Entity<PostalOffice>(e =>
        {
            Foundation<PostalOffice>();
            e.Property(x => x.PinCode).HasMaxLength(6);
            e.Property(x => x.OfficeName).HasMaxLength(200);
            e.Property(x => x.OfficeType).HasMaxLength(50);
            e.Property(x => x.DeliveryStatus).HasMaxLength(30);
            e.Property(x => x.CircleName).HasMaxLength(150);
            e.Property(x => x.RegionName).HasMaxLength(150);
            e.Property(x => x.DivisionName).HasMaxLength(150);
            e.Property(x => x.DistrictName).HasMaxLength(150);
            e.Property(x => x.StateName).HasMaxLength(150);
            // No unique index on PinCode: one PIN may cover many offices.
            e.HasIndex(x => x.PinCode);
            e.HasIndex(x => new { x.DistrictName, x.StateName });
        });
        modelBuilder.Entity<UnitConversion>(e =>
        {
            Foundation<UnitConversion>();
            e.Property(x => x.FromUnitCode).HasMaxLength(16);
            e.Property(x => x.ToUnitCode).HasMaxLength(16);
            e.Property(x => x.Factor).HasPrecision(28, 12);
            e.HasIndex(x => new { x.TenantKey, x.ProductId, x.FromUnitCode, x.ToUnitCode });
        });
        modelBuilder.Entity<PaymentTermDefinition>(e =>
        {
            Foundation<PaymentTermDefinition>();
            e.Property(x => x.Code).HasMaxLength(24);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Kind).HasMaxLength(20);
            e.HasIndex(x => x.Code).IsUnique().HasFilter("[TenantKey] IS NULL AND [Code] <> ''");
            e.HasIndex(x => new { x.TenantKey, x.Code }).IsUnique()
                .HasFilter("[TenantKey] IS NOT NULL AND [Code] <> ''");
        });
        modelBuilder.Entity<TaxType>(e =>
        {
            Foundation<TaxType>();
            e.Property(x => x.Code).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.Kind).HasMaxLength(20);
            e.Property(x => x.CountryCode).HasMaxLength(2);
            e.HasIndex(x => new { x.CountryCode, x.Code }).IsUnique();
        });
        modelBuilder.Entity<HsnSacCode>(e =>
        {
            Foundation<HsnSacCode>();
            e.Property(x => x.Kind).HasMaxLength(5);
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.ParentCode).HasMaxLength(20);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Source).HasMaxLength(200);
            e.Property(x => x.SourceReference).HasMaxLength(300);
            e.HasIndex(x => new { x.Kind, x.Code }).IsUnique();
            e.HasIndex(x => new { x.Kind, x.ParentCode });
        });
        modelBuilder.Entity<GstNotification>(e =>
        {
            Foundation<GstNotification>();
            e.Property(x => x.NotificationNumber).HasMaxLength(120);
            e.Property(x => x.SourceUrl).HasMaxLength(1000);
            e.Property(x => x.VerificationStatus).HasMaxLength(30);
            e.HasIndex(x => x.NotificationNumber).IsUnique();
        });
        modelBuilder.Entity<ImportBatch>(e =>
        {
            Foundation<ImportBatch>();
            e.Property(x => x.DatasetCode).HasMaxLength(40);
            e.Property(x => x.SourceName).HasMaxLength(200);
            e.Property(x => x.SourceVersion).HasMaxLength(80);
            e.Property(x => x.SourceUrl).HasMaxLength(1000);
            e.Property(x => x.License).HasMaxLength(200);
            e.Property(x => x.FileName).HasMaxLength(300);
            e.Property(x => x.FileHash).HasMaxLength(64);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasIndex(x => new { x.DatasetCode, x.CreatedAtUtc });
        });
        modelBuilder.Entity<ImportStagedRow>(e =>
        {
            Foundation<ImportStagedRow>();
            e.Property(x => x.Error).HasMaxLength(1000);
            e.HasIndex(x => x.BatchId);
        });
        modelBuilder.Entity<ReferenceDataVersion>(e =>
        {
            Foundation<ReferenceDataVersion>();
            e.Property(x => x.DatasetCode).HasMaxLength(40);
            e.Property(x => x.SourceVersion).HasMaxLength(80);
            e.Property(x => x.SourceHash).HasMaxLength(64);
            e.Property(x => x.Status).HasMaxLength(20);
            e.HasIndex(x => new { x.DatasetCode, x.Version }).IsUnique();
        });

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property("RowVersion")
                    .IsRowVersion();

                // Shared-database tenant filter. A null TenantKey is a legacy single-tenant row; shared mode should backfill and preferably not use null.
                if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType) && entityType.ClrType != typeof(Invoice))
                {
                    typeof(AppDbContext)
                        .GetMethod(nameof(ApplyTenantFilter), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
                        .MakeGenericMethod(entityType.ClrType)
                        .Invoke(this, [modelBuilder]);
                }
            }

            foreach (var property in entityType.GetProperties())
            {
                if (property.ClrType == typeof(decimal) || property.ClrType == typeof(decimal?))
                {
                    property.SetPrecision(18);
                    property.SetScale(4);
                }
            }
        }
    }

    private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder) where TEntity : BaseEntity =>
        modelBuilder.Entity<TEntity>()
            .HasQueryFilter(e => e.TenantKey == FilterTenantKey || (!SharedTenantIsolation && e.TenantKey == null));

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var changes = new List<EntityChange>();
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAtUtc = now;
                entry.Entity.UpdatedAtUtc = now;
                entry.Entity.TenantKey = _tenantKey; // always server context; null = legacy single-tenant
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAtUtc = now;
                if (_tenantKey is not null) entry.Entity.TenantKey = _tenantKey;
            }

            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted &&
                !SilentEntities.Contains(entry.Entity.GetType()))
            {
                var action = entry.State switch
                {
                    EntityState.Added => "created",
                    EntityState.Modified => "updated",
                    _ => "deleted"
                };
                changes.Add(new EntityChange(entry.Entity.GetType().Name, action, entry.Entity.Id, _tenantKey, _branchId));
            }
        }

        var saved = await base.SaveChangesAsync(cancellationToken);
        if (changes.Count > 0) await _changes.NotifyAsync(changes, cancellationToken);
        return saved;
    }

    Task<int> IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
        SaveChangesAsync(cancellationToken);
}

