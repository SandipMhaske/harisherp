using System.Net.Http.Json;
using HarishERP.Api;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class ClientCreditTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public ClientCreditTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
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
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase("client-credit"));
            });
        });
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task GetCredit_ReturnsOverpaymentAsSource()
    {
        await SetupAuth();
        var seed = await SeedAsync("Credit Client A", "CCA", imported: false);

        var res = await _client.GetAsync($"/api/clients/{seed.ClientId}/credit");
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonCreditResponse>();

        Assert.NotNull(body);
        Assert.Equal(200m, body!.Available);
        var source = Assert.Single(body.Sources);
        Assert.Equal(seed.OverpaidBillId, source.BillId);
        Assert.Equal("CCA-1", source.InvoiceNumber);
        Assert.Equal(200m, source.Overpaid);
    }

    [Fact]
    public async Task ApplyCredit_MovesCreditBetweenBills_AndUpdatesPaymentState()
    {
        await SetupAuth();
        var seed = await SeedAsync("Credit Client B", "CCB", imported: false);

        var res = await _client.PostAsJsonAsync($"/api/invoices/{seed.TargetBillId}/apply-credit", new { amount = 150m });
        if (!res.IsSuccessStatusCode)
            throw new Exception($"Apply credit failed ({res.StatusCode}): {await res.Content.ReadAsStringAsync()}");
        var body = await res.Content.ReadFromJsonAsync<JsonApplyResponse>();

        Assert.NotNull(body);
        Assert.Equal(150m, body!.AmountApplied);
        var consumed = Assert.Single(body.Sources);
        Assert.Equal(seed.OverpaidBillId, consumed.BillId);
        Assert.Equal(150m, consumed.Amount);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sourceBill = await db.Invoices.Include(i => i.Payments).SingleAsync(i => i.Id == seed.OverpaidBillId);
        var transferred = Assert.Single(sourceBill.Payments, p => p.PaymentMode == "credit-transferred-out");
        Assert.Equal(-150m, transferred.Amount);
        Assert.Equal(seed.TargetBillId, transferred.CreditTargetBillId);
        Assert.Equal(1050m, sourceBill.PaidAmount);
        Assert.Equal("paid", sourceBill.PaymentStatus);

        var target = await db.Invoices.Include(i => i.Payments).SingleAsync(i => i.Id == seed.TargetBillId);
        var applied = Assert.Single(target.Payments, p => p.PaymentMode == "credit-applied");
        Assert.Equal(150m, applied.Amount);
        Assert.Contains(seed.OverpaidBillId.ToString(), applied.CreditSourceBillIds ?? "");
        Assert.Contains("CCB-1", applied.Notes);
        Assert.Equal(150m, target.PaidAmount);
        Assert.Equal("partial", target.PaymentStatus);

        var remaining = await _client.GetFromJsonAsync<JsonCreditResponse>($"/api/clients/{seed.ClientId}/credit");
        Assert.NotNull(remaining);
        Assert.Equal(50m, remaining!.Available);
    }

    [Fact]
    public async Task ApplyCredit_ImportedBillWithoutPayments_MaterialisesOpeningBalance()
    {
        await SetupAuth();
        var seed = await SeedAsync("Credit Client C", "CCC", imported: true);

        var res = await _client.PostAsJsonAsync($"/api/invoices/{seed.TargetBillId}/apply-credit", new { amount = 100m });
        res.EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sourceBill = await db.Invoices.Include(i => i.Payments).SingleAsync(i => i.Id == seed.OverpaidBillId);
        var opening = Assert.Single(sourceBill.Payments, p => p.PaymentMode == "opening-balance");
        Assert.Equal(1200m, opening.Amount);
        Assert.Equal(sourceBill.InvoiceDate, opening.PaymentDate);
        Assert.Equal("Imported paid amount", opening.Notes);
        var transferred = Assert.Single(sourceBill.Payments, p => p.PaymentMode == "credit-transferred-out");
        Assert.Equal(-100m, transferred.Amount);
        Assert.Equal(1100m, sourceBill.PaidAmount);
        Assert.Equal("paid", sourceBill.PaymentStatus);

        var target = await db.Invoices.Include(i => i.Payments).SingleAsync(i => i.Id == seed.TargetBillId);
        Assert.Equal(100m, target.PaidAmount);
        Assert.Equal("partial", target.PaymentStatus);

        var remaining = await _client.GetFromJsonAsync<JsonCreditResponse>($"/api/clients/{seed.ClientId}/credit");
        Assert.NotNull(remaining);
        Assert.Equal(100m, remaining!.Available);
    }

    [Fact]
    public async Task ApplyCredit_CapsAtTargetOutstanding()
    {
        await SetupAuth();
        var seed = await SeedAsync("Credit Client D", "CCD", imported: false, sourcePaid: 1500m, targetTotal: 200m);

        var res = await _client.PostAsJsonAsync($"/api/invoices/{seed.TargetBillId}/apply-credit", new { amount = 2000m });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonApplyResponse>();
        Assert.Equal(200m, body!.AmountApplied);

        var remaining = await _client.GetFromJsonAsync<JsonCreditResponse>($"/api/clients/{seed.ClientId}/credit");
        Assert.Equal(300m, remaining!.Available);
    }

    private async Task<SeedData> SeedAsync(string clientName, string prefix, bool imported, decimal sourcePaid = 1200m, decimal targetTotal = 500m)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var client = new Client { Name = clientName };
        db.Clients.Add(client);

        var source = new Invoice
        {
            // Historical imports have no ClientId; the name fallback must still find them.
            ClientId = imported ? null : client.Id,
            ClientNameSnapshot = clientName,
            InvoiceNumber = prefix + "-1",
            InvoiceDate = DateTime.UtcNow.Date.AddDays(-10),
            Total = 1000m,
            PaidAmount = sourcePaid,
            PaymentStatus = "paid"
        };
        if (!imported)
        {
            source.Payments.Add(new InvoicePayment
            {
                InvoiceId = source.Id,
                Amount = sourcePaid,
                PaymentMode = "cash",
                PaymentDate = source.InvoiceDate
            });
        }

        var target = new Invoice
        {
            ClientId = client.Id,
            ClientNameSnapshot = clientName,
            InvoiceNumber = prefix + "-2",
            InvoiceDate = DateTime.UtcNow.Date,
            Total = targetTotal,
            PaymentStatus = "unpaid"
        };

        db.Invoices.AddRange(source, target);
        await db.SaveChangesAsync();
        return new SeedData(client.Id, source.Id, target.Id);
    }

    private async Task SetupAuth()
    {
        await _client.PostAsJsonAsync("/api/auth/setup", new
        {
            username = "owner_it", password = "password123", email = "owner_it@b.com", name = "Owner"
        });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = "owner_it", password = "password123" });
        if (!login.IsSuccessStatusCode)
            throw new Exception($"Login failed ({login.StatusCode}): {await login.Content.ReadAsStringAsync()}");
        var body = await login.Content.ReadFromJsonAsync<JsonLoginResponse>();
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", body?.AccessToken ?? "");
    }

    private sealed record SeedData(Guid ClientId, Guid OverpaidBillId, Guid TargetBillId);

    private sealed class JsonLoginResponse
    {
        public string AccessToken { get; set; } = "";
    }

    private sealed class JsonCreditResponse
    {
        public decimal Available { get; set; }
        public List<JsonCreditSource> Sources { get; set; } = new();
    }

    private sealed class JsonApplyResponse
    {
        public decimal AmountApplied { get; set; }
        public List<JsonCreditSource> Sources { get; set; } = new();
    }

    private sealed class JsonCreditSource
    {
        public Guid BillId { get; set; }
        public string InvoiceNumber { get; set; } = "";
        public decimal Overpaid { get; set; }
        public decimal Amount { get; set; }
        public DateTime InvoiceDate { get; set; }
    }
}
