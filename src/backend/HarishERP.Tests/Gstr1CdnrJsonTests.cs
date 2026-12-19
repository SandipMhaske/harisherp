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

public class Gstr1CdnrJsonTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;

    public Gstr1CdnrJsonTests(WebApplicationFactory<Program> factory)
    {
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
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase("gstr1-cdnr-json"));
            });
        });
        _services = app.Server.Services;
        _client = app.CreateClient();
    }

    [Fact]
    public async Task CdnrJson_UsesLegacyShape_AndSkipsNotesWithoutGstin()
    {
        await SetupAuth();
        await SeedAsync();

        var response = await _client.GetAsync("/api/reports/gstr1/cdnr/json?from=2026-11-01&to=2026-11-30");
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = doc.RootElement;

        Assert.Equal("GST3.1.6", root.GetProperty("version").GetString());
        Assert.Equal("hash", root.GetProperty("hash").GetString());
        Assert.Equal("112026", root.GetProperty("fp").GetString());

        var cdnr = root.GetProperty("cdnr");
        Assert.Equal(1, cdnr.GetArrayLength());
        var group = cdnr[0];
        Assert.Equal("27AAAAA0000A1Z5", group.GetProperty("ctin").GetString());
        var notes = group.GetProperty("nt");
        Assert.Equal(1, notes.GetArrayLength());

        var note = notes[0];
        Assert.Equal("C", note.GetProperty("ntty").GetString());
        Assert.Equal("CN-JSON-001", note.GetProperty("nt_num").GetString());
        Assert.Equal("15-11-2026", note.GetProperty("nt_dt").GetString());
        Assert.Equal(118m, note.GetProperty("val").GetDecimal());
        Assert.Equal("27", note.GetProperty("pos").GetString());
        Assert.Equal("N", note.GetProperty("rchrg").GetString());
        Assert.Equal("R", note.GetProperty("inv_typ").GetString());
        Assert.False(note.TryGetProperty("originalInvoiceRef", out _));

        var items = note.GetProperty("itms");
        Assert.Equal(1, items.GetArrayLength());
        Assert.Equal(1, items[0].GetProperty("num").GetInt32());
        var det = items[0].GetProperty("itm_det");
        Assert.Equal(18m, det.GetProperty("rt").GetDecimal());
        Assert.Equal(100m, det.GetProperty("txval").GetDecimal());
        Assert.Equal(9m, det.GetProperty("camt").GetDecimal());
        Assert.Equal(9m, det.GetProperty("samt").GetDecimal());
        Assert.Equal(0m, det.GetProperty("iamt").GetDecimal());
        Assert.Equal(0m, det.GetProperty("csamt").GetDecimal());
    }

    private async Task SetupAuth()
    {
        const string uname = "owner_cdnr";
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
        var client = new Client { Name = "Acme Ltd", State = "Maharashtra", Gstin = "27AAAAA0000A1Z5" };
        db.Clients.Add(client);

        var note = new Invoice
        {
            InvoiceNumber = "CN-JSON-001",
            InvoiceType = "credit-note",
            ClientId = client.Id,
            ClientNameSnapshot = "Acme Ltd",
            ClientGstinSnapshot = "27AAAAA0000A1Z5",
            PlaceOfSupply = "Maharashtra",
            ReverseCharge = false,
            ClientIsSEZ = false,
            InvoiceDate = new DateTime(2026, 11, 15),
            Total = 118m,
            IsInterstate = false
        };
        note.Items.Add(new InvoiceItem { InvoiceId = note.Id, ProductNameSnapshot = "Widget", TaxPercent = 18m, Taxable = 100m, Tax = 18m, Cess = 0m });
        db.Invoices.Add(note);

        var skipped = new Invoice
        {
            InvoiceNumber = "CN-NO-GSTIN",
            InvoiceType = "credit-note",
            ClientNameSnapshot = "Walk-in",
            InvoiceDate = new DateTime(2026, 11, 16),
            Total = 10m
        };
        skipped.Items.Add(new InvoiceItem { InvoiceId = skipped.Id, ProductNameSnapshot = "Misc", TaxPercent = 0m, Taxable = 10m, Tax = 0m });
        db.Invoices.Add(skipped);

        await db.SaveChangesAsync();
    }

    private sealed class LoginResponse
    {
        public string AccessToken { get; set; } = "";
    }
}
