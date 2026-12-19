using System.Text.Json;
using HarishERP.Api.Controllers;
using HarishERP.Api.Services;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Seed;
using HarishERP.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace HarishERP.Tests;

public class FoundationTests
{
    private sealed class FakeTenant(string? key = null, string? branch = null) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => branch;
    }

    private static AppDbContext NewDb(string name, string? tenantKey = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(name)
            .Options;
        return new AppDbContext(options, null, new FakeTenant(tenantKey));
    }

    private static ConfigurationResolver NewResolver(AppDbContext db, string? tenantKey = null, string? branch = null) =>
        new(db, new MemoryCache(new MemoryCacheOptions()), new FakeTenant(tenantKey, branch));

    [Fact]
    public async Task Seeder_IsIdempotent_AndSeedsReferenceData()
    {
        var name = $"foundation-seed-{Guid.NewGuid():N}";
        await using var seedDb = NewDb(name);

        var first = await FoundationSeeder.SeedAsync(seedDb);
        first.ReferenceChanged.Should().BeTrue();
        first.States.Should().Be(38);
        first.Countries.Should().Be(10);
        first.Currencies.Should().Be(9);
        first.ConfigKeys.Should().BeGreaterThanOrEqualTo(10);

        var second = await FoundationSeeder.SeedAsync(seedDb);
        second.ReferenceChanged.Should().BeFalse();
        second.ConfigChanged.Should().BeFalse();
        second.States.Should().Be(first.States);
        second.Countries.Should().Be(first.Countries);
        second.ConfigKeys.Should().Be(first.ConfigKeys);
    }

    [Fact]
    public async Task Seeder_SeedsStableIndiaStateCodes_AndNeverOverwritesEdits()
    {
        var name = $"foundation-states-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);

        var mh = await db.StateRegions.SingleAsync(s => s.Code == "MH");
        mh.GstStateCode.Should().Be("27");
        (await db.StateRegions.SingleAsync(s => s.Code == "UP")).GstStateCode.Should().Be("09");
        (await db.StateRegions.SingleAsync(s => s.Code == "DL")).GstStateCode.Should().Be("07");

        mh.Name = "Maharashtra (edited)";
        await db.SaveChangesAsync();

        await FoundationSeeder.SeedAsync(db);
        (await db.StateRegions.SingleAsync(s => s.Code == "MH")).Name.Should().Be("Maharashtra (edited)");
    }

    [Fact]
    public async Task Resolver_AppliesPrecedence_UserBranchCompanyTenantIndustryCountry()
    {
        var name = $"foundation-config-{Guid.NewGuid():N}";
        await using (var seedDb = NewDb(name))
            await FoundationSeeder.SeedAsync(seedDb);

        await using (var db = NewDb(name, "t1"))
        {
            void Add(string scope, string? scopeRef, string value) =>
                db.ConfigurationEntries.Add(new ConfigurationEntry
                {
                    Scope = scope, ScopeRef = scopeRef, Key = "test.chain", ValueJson = JsonSerializer.Serialize(value)
                });
            Add(ConfigurationScopes.Country, "IN", "country");
            Add(ConfigurationScopes.Industry, "general-trading", "industry");
            Add(ConfigurationScopes.Tenant, "t1", "tenant");
            Add(ConfigurationScopes.Company, "c1", "company");
            Add(ConfigurationScopes.Branch, "b1", "branch");
            Add(ConfigurationScopes.User, "u1", "user");
            await db.SaveChangesAsync();
        }

        await using var readDb = NewDb(name, "t1");
        var resolver = NewResolver(readDb, "t1");

        async Task<string> Resolve(string? user, string? branch) =>
            (await resolver.ResolveAsync(new ConfigurationContext("IN", "general-trading", "c1", branch, user), default))
                ["test.chain"].Value.GetString()!;

        (await Resolve("u1", "b1")).Should().Be("user");
        (await Resolve(null, "b1")).Should().Be("branch");
        (await Resolve(null, null)).Should().Be("company");

        // Fallback to the seeded platform default when only higher scopes are removed.
        var onlyDefaults = await FoundationSeeder.SeedAsync(readDb);
        onlyDefaults.ReferenceChanged.Should().BeFalse();
        var value = (await resolver.ResolveAsync(
            new ConfigurationContext("IN", null, null, null, null), default))["localization.currency"];
        value.Value.GetString().Should().Be("INR");
        value.SourceScope.Should().Be(ConfigurationScopes.Platform);
    }

    [Fact]
    public async Task TenantRows_AreInvisibleToAnotherTenant()
    {
        var name = $"foundation-isolation-{Guid.NewGuid():N}";
        await using (var t1 = NewDb(name, "t1"))
        {
            t1.ConfigurationEntries.Add(new ConfigurationEntry
            {
                Scope = ConfigurationScopes.Tenant, ScopeRef = "t1", Key = "secret.key", ValueJson = "\"t1\""
            });
            t1.Suppliers.Add(new Supplier { Name = "T1 Supplier", Gstin = "" });
            await t1.SaveChangesAsync();
        }

        await using var t2 = NewDb(name, "t2");
        (await t2.ConfigurationEntries.AnyAsync(e => e.Key == "secret.key")).Should().BeFalse();
        (await t2.Suppliers.AnyAsync(s => s.Name == "T1 Supplier")).Should().BeFalse();
    }

    [Fact]
    public async Task Supplier_CreateRejectsDuplicateGstin_AndNormalizesCase()
    {
        var name = $"foundation-supplier-{Guid.NewGuid():N}";
        await using var db = NewDb(name, "t1");
        var controller = new SuppliersController(db);

        var validGstin = "27AAPFU0939F1ZV"; // format- and checksum-valid sample
        var created = await controller.Create(new SaveSupplierRequest
        {
            Name = "Acme Traders", Gstin = validGstin.ToLowerInvariant()
        }, default);
        created.Result.Should().BeOfType<OkObjectResult>();

        var duplicate = await controller.Create(new SaveSupplierRequest
        {
            Name = "Acme Duplicate", Gstin = validGstin
        }, default);
        duplicate.Result.Should().BeOfType<ConflictObjectResult>();

        var stored = await db.Suppliers.SingleAsync();
        stored.Gstin.Should().Be(validGstin);
    }

    [Fact]
    public async Task AccountImport_IsIdempotent_AndKeepsEditedNames()    {
        var name = $"foundation-accounts-{Guid.NewGuid():N}";
        await using var db = NewDb(name, "t1");
        var controller = new LedgerAccountsController(db);

        var payload = new ImportAccountsRequest
        {
            Accounts =
            [
                new ImportAccountRow { Code = "1000", Name = "Assets", Type = "asset", IsGroup = true },
                new ImportAccountRow { Code = "1110", Name = "Cash in Hand", Type = "asset" },
                new ImportAccountRow { Code = "", Name = "Broken", Type = "asset" }
            ]
        };

        (await controller.Import(payload, default)).Should().BeOfType<OkObjectResult>();
        (await db.LedgerAccounts.CountAsync()).Should().Be(2);

        var cash = await db.LedgerAccounts.SingleAsync(a => a.Code == "1110");
        cash.Name = "Cash (edited)";
        await db.SaveChangesAsync();

        (await controller.Import(payload, default)).Should().BeOfType<OkObjectResult>();
        (await db.LedgerAccounts.CountAsync()).Should().Be(2);
        (await db.LedgerAccounts.SingleAsync(a => a.Code == "1110")).Name.Should().Be("Cash (edited)");
    }

    [Fact]
    public async Task Reference_TenantAddsUnit_VisibleOnlyToThatTenant_AndShadowsPlatform()
    {
        var name = $"foundation-reference-{Guid.NewGuid():N}";
        await using (var seedDb = NewDb(name))
            await FoundationSeeder.SeedAsync(seedDb);

        await using (var t1 = NewDb(name, "t1"))
        {
            var controller = new ReferenceController(t1, new FakeTenant("t1"));

            var created = await controller.CreateUnit(new SaveUnitRequest
            {
                Code = "rol", Name = "Roll", Kind = "count"
            }, default);
            var dto = (created.Result as OkObjectResult)?.Value as UnitDto;
            dto.Should().NotBeNull();
            dto!.Code.Should().Be("ROL");

            var shadow = await controller.CreateUnit(new SaveUnitRequest
            {
                Code = "KGS", Name = "Kilograms (tenant)"
            }, default);
            shadow.Result.Should().BeOfType<OkObjectResult>();

            var units = ((await controller.Units(default)).Result as OkObjectResult)?.Value as List<UnitDto>;
            units!.Should().ContainSingle(u => u.Code == "KGS")
                .Which.Name.Should().Be("Kilograms (tenant)");
            units!.Count.Should().Be(20); // 19 platform + 1 tenant addition, shadow replaces
        }

        await using (var t2 = NewDb(name, "t2"))
        {
            var controller = new ReferenceController(t2, new FakeTenant("t2"));
            var units = ((await controller.Units(default)).Result as OkObjectResult)?.Value as List<UnitDto>;
            units!.Should().NotContain(u => u.Code == "ROL");
            units!.Should().ContainSingle(u => u.Code == "KGS").Which.Name.Should().Be("Kilogram");
        }

        // A re-seed must not mistake a tenant override for a missing platform row.
        await using var seedAgain = NewDb(name);
        await FoundationSeeder.SeedAsync(seedAgain);
        (await seedAgain.UnitsOfMeasurement.CountAsync(u => u.TenantKey == null)).Should().Be(19);
    }

    [Fact]
    public async Task Reference_PlatformRowIsReadOnly_ToTenant()
    {
        var name = $"foundation-reference-ro-{Guid.NewGuid():N}";
        await using (var seedDb = NewDb(name))
            await FoundationSeeder.SeedAsync(seedDb);

        await using var t1 = NewDb(name, "t1");
        var platformUnit = await t1.UnitsOfMeasurement.SingleAsync(u => u.Code == "NOS");
        platformUnit.TenantKey.Should().BeNull();

        var controller = new ReferenceController(t1, new FakeTenant("t1"));
        var update = await controller.UpdateUnit(platformUnit.Id,
            new SaveUnitRequest { Code = "NOS", Name = "Hacked" }, default);
        update.Result.Should().BeOfType<BadRequestObjectResult>();

        var deactivate = await controller.DeactivateUnit(platformUnit.Id, default);
        deactivate.Should().BeOfType<BadRequestObjectResult>();
        (await t1.UnitsOfMeasurement.SingleAsync(u => u.Code == "NOS")).Name.Should().Be("Numbers");
    }

    [Fact]
    public async Task Supplier_FromAnotherTenant_IsNotFoundById()
    {
        var name = $"foundation-supplier-xt-{Guid.NewGuid():N}";
        Guid supplierId;
        await using (var t1 = NewDb(name, "t1"))
        {
            var supplier = new Supplier { Name = "Tenant One Supplier", Gstin = "" };
            t1.Suppliers.Add(supplier);
            await t1.SaveChangesAsync();
            supplierId = supplier.Id;
        }

        await using var t2 = NewDb(name, "t2");
        var controller = new SuppliersController(t2);
        (await controller.Get(supplierId, default)).Result.Should().BeOfType<NotFoundResult>();
        (await controller.Update(supplierId, new SaveSupplierRequest { Name = "Hijack" }, default)).Result
            .Should().BeOfType<NotFoundResult>();
        (await controller.Deactivate(supplierId, default)).Should().BeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task GstRates_AreVersioned_ClosePreviousOpenEndedRow_AndRejectOverlap()
    {
        var name = $"foundation-gst-{Guid.NewGuid():N}";
        await using var db = NewDb(name, "t1");
        var controller = new ReferenceController(db, new FakeTenant("t1"));

        async Task<GstRateDto> Add(DateTime from, DateTime? to) =>
            ((await controller.CreateGstRate(new CreateGstRateRequest(
                "GST-18", "GST 18%", 18m, from, to, "CBIC notification", "TEST-1",
                null, null, true), default)).Result as OkObjectResult)!.Value as GstRateDto
            ?? throw new InvalidOperationException("create failed");

        var v1 = await Add(new DateTime(2026, 1, 1), null);
        v1.Version.Should().Be(1);
        v1.Status.Should().Be("verified");

        var v2 = await Add(new DateTime(2026, 7, 1), null);
        v2.Version.Should().Be(2);

        (await db.GstTaxRates.SingleAsync(r => r.Id == v1.Id)).EffectiveTo
            .Should().Be(new DateTime(2026, 6, 30));

        // A new start closes the open-ended v2, but a range inside an explicit v3 must be rejected.
        var v3 = await Add(new DateTime(2026, 9, 1), new DateTime(2026, 9, 30));
        v3.Version.Should().Be(3);
        (await db.GstTaxRates.SingleAsync(r => r.Id == v2.Id)).EffectiveTo
            .Should().Be(new DateTime(2026, 8, 31));

        var overlap = await controller.CreateGstRate(new CreateGstRateRequest(
            "GST-18", "Overlap", 12m, new DateTime(2026, 9, 15), new DateTime(2026, 10, 15),
            "CBIC notification", "TEST-2", null, null, false), default);
        overlap.Result.Should().BeOfType<ConflictObjectResult>();

        var march = ((await controller.GstRates(new DateTime(2026, 3, 1), default)).Result as OkObjectResult)
            ?.Value as List<GstRateDto>;
        var marchRate = march!.Single();
        marchRate.Rate.Should().Be(18m);
        marchRate.Version.Should().Be(1);

        var august = ((await controller.GstRates(new DateTime(2026, 8, 1), default)).Result as OkObjectResult)
            ?.Value as List<GstRateDto>;
        august!.Single().Version.Should().Be(2);

        var history = ((await controller.GstRateHistory("GST-18", default)).Result as OkObjectResult)
            ?.Value as List<GstRateDto>;
        history!.Count.Should().Be(3);
        history[0].Version.Should().Be(3);
    }
}
