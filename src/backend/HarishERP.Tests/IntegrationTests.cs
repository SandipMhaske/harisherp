using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using HarishERP.Api;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class IntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client;
    private readonly IServiceProvider _services;
    public IntegrationTests(WebApplicationFactory<Program> factory)
    {
        _services = factory.Server.Services;
        _client = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(s =>
            {
                s.AddControllers().AddApplicationPart(typeof(ThrowingController).Assembly);
                // Remove every EF Core registration tied to AppDbContext so InMemory is the sole provider.
                var appDbContextType = typeof(AppDbContext);
                var descriptors = s.Where(d =>
                    d.ServiceType == appDbContextType ||
                    (d.ServiceType.IsGenericType &&
                     (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                      d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                     d.ServiceType.GetGenericArguments().Contains(appDbContextType))).ToList();
                foreach (var d in descriptors) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase("integration"));
            });
        }).CreateClient();
    }

    [Fact]
    public async Task Health_ReturnsOk()
    {
        var res = await _client.GetAsync("/api/health");
        res.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Health_ChecksTenantDatabase()
    {
        var res = await _client.GetAsync("/api/health");
        var body = await res.Content.ReadAsStringAsync();
        Assert.Contains("database", body);
    }

    [Fact]
    public async Task VersionedReceiptsRoute_IsRegistered()
    {
        var res = await _client.GetAsync("/api/v1/receipts");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task CorrelationId_IsEchoed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/health");
        request.Headers.Add("X-Correlation-Id", "trace-123");
        var res = await _client.SendAsync(request);
        Assert.Equal("trace-123", res.Headers.GetValues("X-Correlation-Id").Single());
    }

    [Fact]
    public async Task UnhandledException_ReturnsProblemDetails()
    {
        var res = await _client.GetAsync("/api/test/throw");
        Assert.Equal(HttpStatusCode.InternalServerError, res.StatusCode);
        Assert.Equal("application/problem+json", res.Content.Headers.ContentType?.MediaType);
        var problem = await res.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equal(StatusCodes.Status500InternalServerError, problem!.Status);
        Assert.False(problem.Extensions.ContainsKey("exception"));
        Assert.True(problem.Extensions.ContainsKey("correlationId"));
    }

    [Fact]
    public async Task Protected_Endpoint_RequiresAuth()
    {
        _client.DefaultRequestHeaders.Authorization = null;
        var res = await _client.GetAsync("/api/clients");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task Auth_Login_ReturnsTokens()
    {
        await SetupAuth();
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = "owner_it", password = "password123" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadAsStringAsync();
        Assert.Contains("accessToken", body);
        Assert.Contains("refreshToken", body);
    }

    private string? _token;

    private async Task SetupAuth()
    {
        const string uname = "owner_it";
        // Setup is idempotent-guarded on the server (400 if already configured); ignore that.
        await _client.PostAsJsonAsync("/api/auth/setup", new { username = uname, password = "password123", email = uname + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = uname, password = "password123" });
        if (!login.IsSuccessStatusCode)
        {
            var errBody = await login.Content.ReadAsStringAsync();
            throw new Exception($"Login failed ({login.StatusCode}): {errBody}");
        }
        var body = await login.Content.ReadFromJsonAsync<JsonLoginResponse>();
        _token = body?.AccessToken ?? "";
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _token);
    }

    private Task<HttpResponseMessage> PostJson(string url, object payload, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(payload) };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return _client.SendAsync(request);
    }

    [Fact]
    public async Task CreateBill_ComputesGstTotals()
    {
        await SetupAuth();
        var payload = new
        {
            invoiceType = "tax-invoice",
            clientName = "Acme Ltd",
            profileState = "Maharashtra",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 10, rate = 100m, taxPercent = 18 } }
        };
        var res = await PostJson("/api/bills", payload);
        if (!res.IsSuccessStatusCode)
        {
            var errBody = await res.Content.ReadAsStringAsync();
            throw new Exception($"Bill create failed ({res.StatusCode}): {errBody}");
        }
        var body = await res.Content.ReadFromJsonAsync<JsonBillResponse>() ?? throw new Exception("Bill response missing");
        Assert.Equal(1000m, body.Subtotal);
        Assert.Equal(90m, body.Cgst);
        Assert.Equal(90m, body.Sgst);
        Assert.Equal(1180m, body.Total);
        Assert.Equal("unpaid", body.PaymentStatus);

        var je = await FindJournal($"bill-{body.InvoiceNumber}");
        Assert.Equal("invoice", je.RefType);
        Assert.Contains(je.Lines, l => l.Account == "1130" && l.Debit == 1180m);
        Assert.Contains(je.Lines, l => l.Account == "4110" && l.Credit == 1000m);
        Assert.Contains(je.Lines, l => l.Account == "2120" && l.Credit == 90m);
        Assert.Contains(je.Lines, l => l.Account == "2130" && l.Credit == 90m);
    }

    [Fact]
    public async Task CreateBill_Then_ReceivePayment_UpdatesStatus()
    {
        await SetupAuth();
        var billRes = await PostJson("/api/bills", new
        {
            invoiceType = "tax-invoice",
            clientName = "Acme Ltd",
            profileState = "Maharashtra",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 10, rate = 100m, taxPercent = 18 } }
        });
        if (!billRes.IsSuccessStatusCode)
        {
            var errBody = await billRes.Content.ReadAsStringAsync();
            throw new Exception($"Bill create failed ({billRes.StatusCode}): {errBody}");
        }
        var bill = await billRes.Content.ReadFromJsonAsync<JsonBillResponse>() ?? throw new Exception("Bill response missing");

        using var receiptReq = new HttpRequestMessage(HttpMethod.Post, "/api/receipts")
        {
            Content = JsonContent.Create(new
            {
                amount = bill.Total,
                invoiceId = bill.Id,
                invoiceNumber = bill.InvoiceNumber,
                clientName = "Acme Ltd"
            })
        };
        receiptReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        var receiptRes = await _client.SendAsync(receiptReq);
        if (!receiptRes.IsSuccessStatusCode)
        {
            var errBody = await receiptRes.Content.ReadAsStringAsync();
            throw new Exception($"Receipt create failed ({receiptRes.StatusCode}): {errBody}");
        }
        var receipt = await receiptRes.Content.ReadFromJsonAsync<JsonReceiptResponse>();

        var receiptJe = await FindJournal(receipt!.Id.ToString());
        Assert.Equal("receipt", receiptJe.RefType);
        Assert.Contains(receiptJe.Lines, l => l.Account == "1110" && l.Debit == bill.Total);
        Assert.Contains(receiptJe.Lines, l => l.Account == "1130" && l.Credit == bill.Total);

        var getRes = await _client.GetAsync($"/api/bills/{bill.Id}");
        if (!getRes.IsSuccessStatusCode)
        {
            var errBody = await getRes.Content.ReadAsStringAsync();
            throw new Exception($"Bill get failed ({getRes.StatusCode}): {errBody}");
        }
        var updated = await getRes.Content.ReadFromJsonAsync<JsonBillResponse>() ?? throw new Exception("Bill response missing");
        Assert.Equal(bill.Total, updated.PaidAmount);
        Assert.Equal("paid", updated.PaymentStatus);
    }

    [Fact]
    public async Task CreatePurchase_PreservesPaymentStatus()
    {
        await SetupAuth();
        var res = await PostJson("/api/purchases", new
        {
            supplierName = "Supplier Ltd",
            invoiceNumber = "PUR-001",
            totalAmount = 1000m,
            totalTax = 180m,
            taxableAmount = 1000m,
            paymentStatus = "Partial",
            items = new[] { new { name = "Widget", quantity = 10m, rate = 100m, taxPercent = 18 } }
        });
        if (!res.IsSuccessStatusCode)
        {
            var errBody = await res.Content.ReadAsStringAsync();
            throw new Exception($"Purchase create failed ({res.StatusCode}): {errBody}");
        }
        var body = await res.Content.ReadFromJsonAsync<JsonPurchaseResponse>() ?? throw new Exception("Purchase response missing");
        Assert.Equal("Partial", body.PaymentStatus);

        var je = await FindJournal(body.Id.ToString());
        Assert.Equal("purchase", je.RefType);
        Assert.Contains(je.Lines, l => l.Account == "5210" && l.Debit > 0);
        Assert.Contains(je.Lines, l => l.Account == "2110" && l.Credit > 0);
    }

    [Fact]
    public async Task CreateCreditNote_UsesCnPrefix_AndIsExcludedFromSales()
    {
        await SetupAuth();
        var before = await _client.GetFromJsonAsync<JsonDashboardResponse>("/api/reports/dashboard");

        var payload = new
        {
            clientName = "Acme Ltd",
            profileState = "Maharashtra",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 10, rate = 100m, taxPercent = 18 } }
        };
        var sale = await PostJson("/api/bills", payload);
        sale.EnsureSuccessStatusCode();
        var saleBody = await sale.Content.ReadFromJsonAsync<JsonInvoiceResponse>();

        var noteRes = await PostJson("/api/bills", new
        {
            invoiceType = "credit-note",
            originalInvoiceRef = saleBody!.InvoiceNumber,
            clientName = "Acme Ltd",
            profileState = "Maharashtra",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 10, rate = 100m, taxPercent = 18 } }
        });
        noteRes.EnsureSuccessStatusCode();
        var note = await noteRes.Content.ReadFromJsonAsync<JsonInvoiceResponse>();
        Assert.StartsWith("CN-", note!.InvoiceNumber);
        Assert.Equal("credit-note", note.InvoiceType);
        Assert.Equal(saleBody.InvoiceNumber, note.OriginalInvoiceRef);

        var je = await FindJournal($"bill-{note.InvoiceNumber}");
        Assert.Equal("credit-note", je.RefType);
        Assert.Contains(je.Lines, l => l.Account == "4200" && l.Debit > 0);
        Assert.Contains(je.Lines, l => l.Account == "1130" && l.Credit > 0);

        var after = await _client.GetFromJsonAsync<JsonDashboardResponse>("/api/reports/dashboard");
        Assert.Equal(before!.TotalSales + saleBody.Total, after!.TotalSales);
        Assert.Equal(before.TotalTax + 180m, after.TotalTax);
    }

    [Fact]
    public async Task AddPurchasePayment_PostsJournalAndUpdatesStatus()
    {
        await SetupAuth();
        var purchaseRes = await PostJson("/api/purchases", new
        {
            supplierName = "Supplier Ltd",
            invoiceNumber = "PUR-PAY-001",
            items = new[] { new { name = "Widget", quantity = 10m, rate = 100m, taxPercent = 0 } }
        });
        purchaseRes.EnsureSuccessStatusCode();
        var purchase = await purchaseRes.Content.ReadFromJsonAsync<JsonPurchaseResponse>();

        var first = await _client.PostAsJsonAsync($"/api/purchases/{purchase!.Id}/payments",
            new { amount = 400m, mode = "cash", date = "2026-11-29" });
        if (!first.IsSuccessStatusCode)
            throw new Exception($"Payment failed ({first.StatusCode}): {await first.Content.ReadAsStringAsync()}");
        var firstBody = await first.Content.ReadFromJsonAsync<JsonPaymentResponse>();
        Assert.Equal(400m, firstBody!.PaidAmount);
        Assert.Equal("Partial", firstBody.PaymentStatus);

        var second = await _client.PostAsJsonAsync($"/api/purchases/{purchase.Id}/payments",
            new { amount = 600m, mode = "bank transfer", date = "2026-11-30" });
        second.EnsureSuccessStatusCode();
        var secondBody = await second.Content.ReadFromJsonAsync<JsonPaymentResponse>();
        Assert.Equal(1000m, secondBody!.PaidAmount);
        Assert.Equal("Paid", secondBody.PaymentStatus);

        var je = await FindJournalByRefType("purchase-payment");
        Assert.Contains(je.Lines, l => l.Account == "2110" && l.Debit == 600m);
        Assert.Contains(je.Lines, l => l.Account == "1120" && l.Credit == 600m);

        var updated = await _client.GetFromJsonAsync<JsonPurchaseResponse>($"/api/purchases/{purchase.Id}");
        Assert.Equal(1000m, updated!.PaidAmount);
        Assert.Equal("Paid", updated.PaymentStatus);
    }

    [Fact]
    public async Task CreateExpense_ReturnsCreated()
    {
        await SetupAuth();
        var res = await PostJson("/api/expenses", new
        {
            description = "Office Rent",
            category = "Rent",
            amount = 10000m,
            gstAmount = 1800m,
            gstPercent = 18,
            vendorName = "Landlord",
            paymentMode = "Bank Transfer",
            interstate = false
        });
        if (!res.IsSuccessStatusCode)
        {
            var errBody = await res.Content.ReadAsStringAsync();
            throw new Exception($"Expense create failed ({res.StatusCode}): {errBody}");
        }
        var body = await res.Content.ReadFromJsonAsync<JsonExpenseResponse>() ?? throw new Exception("Expense response missing");
        Assert.Equal("Office Rent", body.Description);
        Assert.Equal(10000m, body.Amount);

        var je = await FindJournal(body.Id.ToString());
        Assert.Equal("expense", je.RefType);
        Assert.Contains(je.Lines, l => l.Account == "5500" && l.Debit == 10000m);
        Assert.Contains(je.Lines, l => l.Account == "1150" && l.Debit == 900m);
        Assert.Contains(je.Lines, l => l.Account == "1160" && l.Debit == 900m);
        Assert.Contains(je.Lines, l => l.Account == "1120" && l.Credit == 11800m);
    }

    [Fact]
    public async Task CreateJournal_RequiresBalancedEntry()
    {
        await SetupAuth();
        var bad = await _client.PostAsJsonAsync("/api/journal", new
        {
            narration = "bad",
            lines = new[] { new { account = "1110", debit = 100m, credit = 0m } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var good = await _client.PostAsJsonAsync("/api/journal", new
        {
            narration = "manual test",
            lines = new[]
            {
                new { account = "1110", debit = 100m, credit = 0m },
                new { account = "4100", debit = 0m, credit = 100m }
            }
        });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);

        var list = await _client.GetAsync("/api/journal?page=1&pageSize=10&refType=manual");
        list.EnsureSuccessStatusCode();
        Assert.Contains("manual test", await list.Content.ReadAsStringAsync());
    }

    private async Task<JsonJournalDetail> FindJournal(string reference)
    {
        var list = await _client.GetFromJsonAsync<JsonJournalList>("/api/journal?page=1&pageSize=500");
        var summary = list?.Items.FirstOrDefault(j => j.Ref == reference)
            ?? throw new Exception($"No journal entry found for ref {reference}");
        return await _client.GetFromJsonAsync<JsonJournalDetail>($"/api/journal/{summary.Id}")
            ?? throw new Exception($"Journal detail missing for ref {reference}");
    }

    private async Task<JsonJournalDetail> FindJournalByRefType(string refType)
    {
        var list = await _client.GetFromJsonAsync<JsonJournalList>($"/api/journal?page=1&pageSize=500&refType={refType}");
        var summary = list?.Items.FirstOrDefault()
            ?? throw new Exception($"No journal entry found for refType {refType}");
        return await _client.GetFromJsonAsync<JsonJournalDetail>($"/api/journal/{summary.Id}")
            ?? throw new Exception($"Journal detail missing for refType {refType}");
    }

    private sealed class JsonJournalList
    {
        public List<JsonJournalSummary> Items { get; set; } = new();
    }

    private sealed class JsonJournalSummary
    {
        public Guid Id { get; set; }
        public string Ref { get; set; } = "";
        public string RefType { get; set; } = "";
    }

    private sealed class JsonJournalDetail
    {
        public string RefType { get; set; } = "";
        public List<JsonJournalLine> Lines { get; set; } = new();
    }

    private sealed class JsonJournalLine
    {
        public string Account { get; set; } = "";
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
    }

    private sealed class JsonLoginResponse
    {
        public string AccessToken { get; set; } = "";
    }

    private sealed class JsonReceiptResponse
    {
        public Guid Id { get; set; }
    }

    private sealed class JsonDashboardResponse
    {
        public decimal TotalSales { get; set; }
        public decimal TotalTax { get; set; }
    }

    private sealed class JsonInvoiceResponse
    {
        public Guid Id { get; set; }
        public string InvoiceNumber { get; set; } = "";
        public string InvoiceType { get; set; } = "";
        public string OriginalInvoiceRef { get; set; } = "";
        public decimal Total { get; set; }
    }

    private sealed class JsonBillResponse
    {
        public Guid Id { get; set; }
        public string InvoiceNumber { get; set; } = "";
        public decimal Subtotal { get; set; }
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Total { get; set; }
        public string PaymentStatus { get; set; } = "";
        public decimal PaidAmount { get; set; }
    }

    private sealed class JsonPurchaseResponse
    {
        public Guid Id { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public string PaymentStatus { get; set; } = "";
    }

    private sealed class JsonPaymentResponse
    {
        public decimal PaidAmount { get; set; }
        public string PaymentStatus { get; set; } = "";
    }

    private sealed class JsonExpenseResponse
    {
        public Guid Id { get; set; }
        public string Description { get; set; } = "";
        public decimal Amount { get; set; }
    }
}
