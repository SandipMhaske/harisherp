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

public class GstReturnSummaryTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public GstReturnSummaryTests(WebApplicationFactory<Program> factory)
    {
        var dbName = $"gst-returns-{Guid.NewGuid():N}";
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
    public async Task Gstr3bAndGstr9_UseBooksWithItcAndFinancialYear()
    {
        await SetupAuth();
        await SeedAsync();

        var response = await _client.GetAsync("/api/reports/gstr3b?from=2026-05-01&to=2026-05-31");
        response.EnsureSuccessStatusCode();
        using (var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync()))
        {
            var root = doc.RootElement;

            var outward = root.GetProperty("outwardSupplies");
            Assert.Equal(800m, outward.GetProperty("taxable").GetDecimal());
            Assert.Equal(72m, outward.GetProperty("cgst").GetDecimal());
            Assert.Equal(72m, outward.GetProperty("sgst").GetDecimal());

            var itc = root.GetProperty("itc");
            Assert.Equal(45m, itc.GetProperty("cgst").GetDecimal());
            Assert.Equal(45m, itc.GetProperty("sgst").GetDecimal());

            var payable = root.GetProperty("netPayable");
            Assert.Equal(27m, payable.GetProperty("cgst").GetDecimal());
            Assert.Equal(27m, payable.GetProperty("sgst").GetDecimal());
            Assert.Equal(1, root.GetProperty("invoiceCount").GetInt32());
            Assert.Equal(1, root.GetProperty("creditNotes").GetProperty("count").GetInt32());
        }

        var current = await GetAsync("/api/reports/gstr9?fy=2026-27");
        Assert.Equal("2026-27", current.GetProperty("fy").GetString());
        Assert.Equal(800m, current.GetProperty("outward").GetProperty("taxable").GetDecimal());
        Assert.Equal(54m, current.GetProperty("taxPaid").GetProperty("total").GetDecimal());
        Assert.Equal(1, current.GetProperty("counts").GetProperty("invoices").GetInt32());

        var prior = await GetAsync("/api/reports/gstr9?fy=2025-26");
        Assert.Equal(300m, prior.GetProperty("outward").GetProperty("taxable").GetDecimal());
        Assert.Equal(0, prior.GetProperty("counts").GetProperty("purchases").GetInt32());
    }

    private async Task<JsonElement> GetAsync(string url)
    {
        var response = await _client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.Clone();
    }

    private async Task SetupAuth()
    {
        const string uname = "owner_gst_returns";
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

        db.Invoices.Add(new Invoice
        {
            InvoiceNumber = "INV-GST-1",
            InvoiceType = "tax-invoice",
            ClientNameSnapshot = "Walk-in",
            InvoiceDate = new DateTime(2026, 5, 10),
            TaxableAmount = 1000m, Cgst = 90m, Sgst = 90m,
            TotalTaxAmount = 180m, Total = 1180m
        });
        db.Invoices.Add(new Invoice
        {
            InvoiceNumber = "CN-GST-1",
            InvoiceType = "credit-note",
            ClientNameSnapshot = "Walk-in",
            InvoiceDate = new DateTime(2026, 5, 20),
            TaxableAmount = 200m, Cgst = 18m, Sgst = 18m,
            TotalTaxAmount = 36m, Total = 236m
        });
        db.Invoices.Add(new Invoice
        {
            InvoiceNumber = "INV-GST-PRIOR",
            InvoiceType = "tax-invoice",
            ClientNameSnapshot = "Walk-in",
            InvoiceDate = new DateTime(2026, 3, 31),
            TaxableAmount = 300m, Cgst = 27m, Sgst = 27m,
            TotalTaxAmount = 54m, Total = 354m
        });
        db.Purchases.Add(new Purchase
        {
            SupplierName = "Supplier",
            InvoiceNumber = "PUR-1",
            Date = new DateTime(2026, 5, 15),
            TaxableAmount = 500m, TotalTax = 90m, Interstate = false, TotalAmount = 590m
        });

        await db.SaveChangesAsync();
    }

    private sealed class LoginResponse
    {
        public string AccessToken { get; set; } = "";
    }
}
