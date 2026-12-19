using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class Gstr1JsonTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public Gstr1JsonTests(WebApplicationFactory<Program> factory)
    {
        var dbName = $"gstr1-json-{Guid.NewGuid():N}";
        var app = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(s =>
            {
                var appDbContextType = typeof(AppDbContext);
                var descriptors = s.Where(d =>
                    d.ServiceType == appDbContextType ||
                    (d.ServiceType.IsGenericType &&
                     (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                      d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                     d.ServiceType.GetGenericArguments().Contains(appDbContextType))).ToList();
                foreach (var d in descriptors) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbName));
            });
        });
        _services = app.Server.Services;
        _client = app.CreateClient();
    }

    [Fact]
    public async Task Json_HasB2bB2csCdnrAndHsnSections()
    {
        await SetupAuth();
        await SeedAsync();

        var response = await _client.GetAsync("/api/reports/gstr1/json?from=2026-11-01&to=2026-11-30");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        Assert.Equal("27AAPFU0939F1ZV", root.GetProperty("gstin").GetString());
        Assert.Equal("112026", root.GetProperty("fp").GetString());

        var b2b = root.GetProperty("b2b");
        Assert.Equal(1, b2b.GetArrayLength());
        Assert.Equal("27AAGCB7383J1Z4", b2b[0].GetProperty("ctin").GetString());
        var inv = b2b[0].GetProperty("inv");
        Assert.Equal(1, inv.GetArrayLength());
        Assert.Equal("INV-JSON-1", inv[0].GetProperty("inum").GetString());
        Assert.Equal("27", inv[0].GetProperty("pos").GetString());
        Assert.Equal(2, inv[0].GetProperty("itms").GetArrayLength());
        Assert.Equal(328m, inv[0].GetProperty("val").GetDecimal());

        var b2cs = root.GetProperty("b2cs");
        Assert.Equal(1, b2cs.GetArrayLength());
        Assert.Equal("INTRA", b2cs[0].GetProperty("sply_ty").GetString());
        Assert.Equal(50m, b2cs[0].GetProperty("txval").GetDecimal());
        Assert.Equal(4.5m, b2cs[0].GetProperty("camt").GetDecimal());
        Assert.Equal(4.5m, b2cs[0].GetProperty("samt").GetDecimal());

        var cdnr = root.GetProperty("cdnr");
        Assert.Equal(1, cdnr.GetArrayLength());
        Assert.Equal("CN-JSON-1", cdnr[0].GetProperty("nt")[0].GetProperty("nt_num").GetString());

        var hsn = root.GetProperty("hsn").GetProperty("data");
        Assert.True(hsn.GetArrayLength() >= 2);
        Assert.Contains(hsn.EnumerateArray(), x => x.GetProperty("hsn_sc").GetString() == "1001");

        var hsnOnly = await _client.GetAsync("/api/reports/gstr1/hsn?from=2026-11-01&to=2026-11-30");
        hsnOnly.EnsureSuccessStatusCode();
        using var hsnDoc = JsonDocument.Parse(await hsnOnly.Content.ReadAsStringAsync());
        Assert.True(hsnDoc.RootElement.GetProperty("data").GetArrayLength() >= 2);
    }

    private async Task SetupAuth()
    {
        const string uname = "owner_gstr1_json";
        await _client.PostAsJsonAsync("/api/auth/setup", new { username = uname, password = "password123", email = uname + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = uname, password = "password123" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
    }

    private async Task SeedAsync()
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.BusinessProfiles.Add(new BusinessProfile { BusinessName = "Seller", State = "Maharashtra", Gstin = "27AAPFU0939F1ZV" });
        var registered = new Client { Name = "Acme Ltd", State = "Maharashtra", Gstin = "27AAGCB7383J1Z4" };
        var walkIn = new Client { Name = "Walk-in" };
        db.Clients.AddRange(registered, walkIn);

        var sale = new Invoice
        {
            InvoiceNumber = "INV-JSON-1",
            InvoiceType = "tax-invoice",
            ClientId = registered.Id,
            ClientNameSnapshot = registered.Name,
            ClientGstinSnapshot = registered.Gstin,
            PlaceOfSupply = "Maharashtra",
            InvoiceDate = new DateTime(2026, 11, 10),
            Total = 328m,
            IsInterstate = false
        };
        sale.Items.Add(new InvoiceItem { InvoiceId = sale.Id, ProductNameSnapshot = "Widget", HsnCodeSnapshot = "1001", Unit = "pcs", Quantity = 2, TaxPercent = 18m, Taxable = 100m, Tax = 18m });
        sale.Items.Add(new InvoiceItem { InvoiceId = sale.Id, ProductNameSnapshot = "Soap", HsnCodeSnapshot = "3401", Unit = "pcs", Quantity = 4, TaxPercent = 5m, Taxable = 200m, Tax = 10m });

        var unregistered = new Invoice
        {
            InvoiceNumber = "INV-JSON-2",
            InvoiceType = "tax-invoice",
            ClientId = walkIn.Id,
            ClientNameSnapshot = walkIn.Name,
            InvoiceDate = new DateTime(2026, 11, 11),
            Total = 59m,
            IsInterstate = false
        };
        unregistered.Items.Add(new InvoiceItem { InvoiceId = unregistered.Id, ProductNameSnapshot = "Pen", HsnCodeSnapshot = "9608", Unit = "pcs", Quantity = 5, TaxPercent = 18m, Taxable = 50m, Tax = 9m });

        var note = new Invoice
        {
            InvoiceNumber = "CN-JSON-1",
            InvoiceType = "credit-note",
            ClientId = registered.Id,
            ClientNameSnapshot = registered.Name,
            ClientGstinSnapshot = registered.Gstin,
            PlaceOfSupply = "Maharashtra",
            InvoiceDate = new DateTime(2026, 11, 15),
            Total = 118m,
            IsInterstate = false
        };
        note.Items.Add(new InvoiceItem { InvoiceId = note.Id, ProductNameSnapshot = "Widget", HsnCodeSnapshot = "1001", Unit = "pcs", Quantity = 1, TaxPercent = 18m, Taxable = 100m, Tax = 18m });

        db.Invoices.AddRange(sale, unregistered, note);
        await db.SaveChangesAsync();
    }

    private sealed class LoginResponse
    {
        public string AccessToken { get; set; } = "";
    }
}
