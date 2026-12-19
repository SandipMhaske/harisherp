using HarishERP.Api.Controllers;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.ReferenceData;
using HarishERP.Infrastructure.Seed;
using HarishERP.Infrastructure.Tenancy;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HarishERP.Tests;

public class ReferencePackageTests
{
    private sealed class FakeTenant(string? key = null) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
    }

    private static AppDbContext NewDb(string name, string? tenantKey = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options,
            null, new FakeTenant(tenantKey));

    private static ImportPreviewRequest Csv(string dataset, string csv) => new()
    {
        DatasetCode = dataset,
        SourceName = "Test source",
        SourceVersion = "TEST-1",
        SourceUrl = "https://example.test/source",
        License = "test-only",
        FileName = dataset + ".csv",
        Content = csv
    };

    [Fact]
    public async Task Seeder_AddsDatasets_Languages_TimeZones_PaymentTerms_AndTaxTypes()
    {
        var name = $"refpkg-seed-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);

        (await db.ReferenceDatasets.CountAsync()).Should().Be(13);
        (await db.ReferenceDatasets.SingleAsync(d => d.Code == "IND-PIN")).Status.Should().Be("pending-source");
        (await db.ReferenceDatasets.SingleAsync(d => d.Code == "GLOBAL-COUNTRIES")).Status.Should().Be("seeded");
        (await db.Languages.CountAsync()).Should().BeGreaterThanOrEqualTo(14);
        (await db.TimeZones.CountAsync()).Should().Be(10);
        (await db.PaymentTerms.CountAsync()).Should().Be(10);
        (await db.TaxTypes.CountAsync()).Should().Be(11);

        var again = await FoundationSeeder.SeedAsync(db);
        again.Datasets.Should().Be(13);
        (await db.ReferenceDatasets.CountAsync()).Should().Be(13);
        (await db.PaymentTerms.CountAsync()).Should().Be(10);
        (await db.TaxTypes.CountAsync()).Should().Be(11);
    }

    [Fact]
    public async Task GeographyImport_ValidatesHierarchy_PreviewThenApply_AndRecordsVersion()
    {
        var name = $"refpkg-geo-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);
        var service = new ReferenceImportService(db);

        var csv = "type,lgdCode,stateCode,districtLgdCode,subDistrictLgdCode,name,nameLocal,pinCode\n" +
                  "district,500,MH,,,Pune,,,\n" +
                  "subdistrict,5001,MH,500,,Haveli,,,\n" +
                  "village,5001001,MH,500,5001,Wagholi,,412207\n" +
                  "village,5001002,MH,500,9999,Orphan,,412207\n";

        var preview = await service.PreviewAsync("IND-GEO-LOCAL",
            new ImportMeta("LGD", "TEST-1", "https://lgdirectory.gov.in/", "GODL-India"),
            "lgd.csv", csv, "tester", default);

        preview.Batch.TotalRecords.Should().Be(4);
        preview.Batch.ValidRecords.Should().Be(3);
        preview.Batch.ErrorRecords.Should().Be(1);
        preview.Errors.Should().ContainSingle().Which.RowNumber.Should().Be(5);

        var apply = await service.ApplyAsync(preview.Batch.Id, "tester", default);
        apply.Status.Should().Be("applied");
        apply.Inserted.Should().Be(3);
        apply.Failed.Should().Be(1);

        (await db.Districts.SingleAsync(d => d.LgdCode == "500")).Name.Should().Be("Pune");
        (await db.SubDistricts.SingleAsync(s => s.LgdCode == "5001")).Name.Should().Be("Haveli");
        var village = await db.Villages.SingleAsync(v => v.LgdCode == "5001001");
        village.PinCode.Should().Be("412207");
        village.SubDistrictId.Should().Be((await db.SubDistricts.SingleAsync(s => s.LgdCode == "5001")).Id);

        var version = await db.ReferenceDataVersions.SingleAsync(v => v.DatasetCode == "IND-GEO-LOCAL");
        version.Version.Should().Be(1);
        version.RecordCount.Should().Be(3);
        version.SourceVersion.Should().Be("TEST-1");

        (await db.ReferenceDatasets.SingleAsync(d => d.Code == "IND-GEO-LOCAL")).Status.Should().Be("imported");

        // Re-importing the same parent key updates in place rather than duplicating.
        var second = await service.PreviewAsync("IND-GEO-LOCAL",
            new ImportMeta("LGD", "TEST-2", "https://lgdirectory.gov.in/", "GODL-India"),
            "lgd.csv", "type,lgdCode,stateCode,districtLgdCode,subDistrictLgdCode,name,nameLocal,pinCode\n" +
                       "district,500,MH,,,Pune City,,,\n", "tester", default);
        await service.ApplyAsync(second.Batch.Id, "tester", default);
        (await db.Districts.SingleAsync(d => d.LgdCode == "500")).Name.Should().Be("Pune City");
        (await db.Districts.CountAsync(d => d.LgdCode == "500")).Should().Be(1);
    }

    [Fact]
    public async Task PinImport_RejectsBadPin_AndAllowsManyOfficesPerPin()
    {
        var name = $"refpkg-pin-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);
        var service = new ReferenceImportService(db);

        var preview = await service.PreviewAsync("IND-PIN",
            new ImportMeta("India Post", "TEST-1", "https://data.gov.in/", "check license"),
            "pin.csv", "pinCode,officeName,officeType,deliveryStatus,circleName,regionName,divisionName,districtName,stateName\n" +
                       "412207,Wagholi S.O,Sub Office,Delivery,Maharashtra,Pune,Pune,Pune,Maharashtra\n" +
                       "412207,Wagholi Gaon B.O,Branch Office,Non-Delivery,Maharashtra,Pune,Pune,Pune,Maharashtra\n" +
                       "12345,Broken,Sub Office,Delivery,Maharashtra,Pune,Pune,Pune,Maharashtra\n",
            "tester", default);

        preview.Batch.ValidRecords.Should().Be(2);
        preview.Batch.ErrorRecords.Should().Be(1);
        preview.Errors.Single().Error.Should().Contain("six digits");

        await service.ApplyAsync(preview.Batch.Id, "tester", default);
        (await db.PostalOffices.CountAsync(o => o.PinCode == "412207")).Should().Be(2);
    }

    [Fact]
    public async Task Import_RejectsSeededDataset_AndStatutoryRowsWithoutSource()
    {
        var name = $"refpkg-import-rules-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);
        var service = new ReferenceImportService(db);

        var seeded = () => service.PreviewAsync("GLOBAL-COUNTRIES",
            new ImportMeta("ISO", "TEST-1", "https://iso.org", "free code use"),
            "countries.csv", "code,name\nXX,Nowhere\n", "tester", default);
        await seeded.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*seeded or template-managed*");

        var noSource = () => service.PreviewAsync("IND-GST",
            new ImportMeta("", "", "", ""), "gst.csv",
            "type,code,rate,effectiveFrom,source,description\nrate,GST-18,18,2026-01-01,CBIC,GST 18\n",
            "tester", default);
        await noSource.Should().ThrowAsync<ArgumentException>()
            .WithMessage("*SourceName and SourceVersion*");

        var noRowSource = () => service.PreviewAsync("IND-GST",
            new ImportMeta("CBIC", "TEST-1", "https://cbic-gst.gov.in", "official"),
            "gst.csv", "type,code,rate,effectiveFrom,source,description\nrate,GST-18,18,2026-01-01,,GST 18\n",
            "tester", default);
        // Preview succeeds but the row is rejected; nothing untraceable is applied.
        var result = await noRowSource();
        result.Batch.ValidRecords.Should().Be(0);
        result.Batch.ErrorRecords.Should().Be(1);
    }

    [Fact]
    public async Task GstRateImport_ClosesOpenEndedPreviousRate_AndKeepsVersionChain()
    {
        var name = $"refpkg-gst-{Guid.NewGuid():N}";
        await using var db = NewDb(name);
        await FoundationSeeder.SeedAsync(db);
        var service = new ReferenceImportService(db);

        async Task ApplyRates(string from, string rate)
        {
            var preview = await service.PreviewAsync("IND-GST",
                new ImportMeta("CBIC", "TEST-" + from, "https://cbic-gst.gov.in/", "official publication"),
                "gst.csv",
                "type,code,rate,effectiveFrom,source,sourceReference,description\n" +
                $"rate,GST-18,{rate},{from},CBIC,9/2025-Central Tax (Rate),GST 18\n",
                "tester", default);
            preview.Batch.ErrorRecords.Should().Be(0);
            (await service.ApplyAsync(preview.Batch.Id, "tester", default)).Status.Should().Be("applied");
        }

        await ApplyRates("2026-01-01", "18");
        await ApplyRates("2026-09-17", "18");

        var rates = await db.GstTaxRates.Where(r => r.Code == "GST-18").OrderBy(r => r.EffectiveFrom).ToListAsync();
        rates.Should().HaveCount(2);
        rates[0].EffectiveTo.Should().Be(new DateTime(2026, 9, 16));
        rates[0].Rate.Should().Be(18m);
        rates[1].Version.Should().Be(2);
        rates[1].SourceReference.Should().Be("9/2025-Central Tax (Rate)");
        rates[1].LastVerifiedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task PaymentTerm_AndUnitConversion_TenantRowsStayIsolated()
    {
        var name = $"refpkg-tenant-{Guid.NewGuid():N}";
        Guid platformConversionId;
        await using (var seedDb = NewDb(name))
        {
            await FoundationSeeder.SeedAsync(seedDb);
            var platformConversion = new UnitConversion
            {
                FromUnitCode = "KG", ToUnitCode = "G", Factor = 1000m
            };
            seedDb.UnitConversions.Add(platformConversion);
            await seedDb.SaveChangesAsync();
            platformConversionId = platformConversion.Id;
        }

        await using (var t1 = NewDb(name, "t1"))
        {
            var controller = new ReferencePackageController(t1, new ReferenceImportService(t1), new FakeTenant("t1"));

            // Platform conversions are visible but not writable from a hosted tenant.
            (await controller.DeleteUnitConversion(platformConversionId, default))
                .Should().BeOfType<BadRequestObjectResult>();

            var created = await controller.CreatePaymentTerm(new SavePaymentTermRequest
            {
                Code = "NET90", Name = "Net 90 Days", Days = 90
            }, default);
            var term = (created.Result as OkObjectResult)?.Value as PaymentTermDto;
            term.Should().NotBeNull();
            term!.IsTenantOwned.Should().BeTrue();

            var terms = ((await controller.PaymentTerms(default)).Result as OkObjectResult)?.Value as List<PaymentTermDto>;
            terms!.Should().ContainSingle(t => t.Code == "NET90");

            var conv = await controller.CreateUnitConversion(new SaveUnitConversionRequest
            {
                FromUnitCode = "BOX", ToUnitCode = "NOS", Factor = 24m
            }, default);
            var dto = (conv.Result as OkObjectResult)?.Value as UnitConversionDto;
            dto!.Factor.Should().Be(24m);

            var duplicate = await controller.CreateUnitConversion(new SaveUnitConversionRequest
            {
                FromUnitCode = "BOX", ToUnitCode = "NOS", Factor = 12m
            }, default);
            duplicate.Result.Should().BeOfType<ConflictObjectResult>();
        }

        await using (var t2 = NewDb(name, "t2"))
        {
            var controller = new ReferencePackageController(t2, new ReferenceImportService(t2), new FakeTenant("t2"));
            var terms = ((await controller.PaymentTerms(default)).Result as OkObjectResult)?.Value as List<PaymentTermDto>;
            terms!.Should().NotContain(t => t.Code == "NET90");

            var conversions = ((await controller.UnitConversions(default)).Result as OkObjectResult)
                ?.Value as List<UnitConversionDto>;
            conversions!.Should().Contain(c => c.FromUnitCode == "KG" && c.ToUnitCode == "G");
            conversions!.Should().NotContain(c => c.FromUnitCode == "BOX");
        }
    }
}
