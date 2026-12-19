using System.Linq;
using System.Net;
using System.Net.Http;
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

public class InvoicePipelineTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly string _dbName = $"invoice-pipeline-{Guid.NewGuid():N}";

    public InvoicePipelineTests(WebApplicationFactory<Program> factory)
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
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            });
        });
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task InvoiceCreate_AppliesStockSignAndMoves()
    {
        await SetupAuth();
        var productId = await CreateProduct("Pipeline Widget", 100m);

        var sale = await PostBill(new
        {
            invoiceNumber = "PIPE-INV-1",
            invoiceType = "tax-invoice",
            items = new[] { new { productId = productId.ToString(), quantity = 3m, rate = 10m, taxPercent = 0m } }
        });
        sale.EnsureSuccessStatusCode();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(97m, (await db.Products.SingleAsync(p => p.Id == productId)).Stock);
            var moves = await db.StockMoves.Where(m => m.ProductId == productId).ToListAsync();
            Assert.Contains(moves, m => m.Delta == -3m && m.Qty == 3m && m.Reason == "sale" && m.Type == "adjustment");
        }

        var note = await PostBill(new
        {
            invoiceNumber = "PIPE-CN-1",
            invoiceType = "credit-note",
            items = new[] { new { productId = productId.ToString(), quantity = 2m, rate = 10m, taxPercent = 0m } }
        });
        note.EnsureSuccessStatusCode();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(99m, (await db.Products.SingleAsync(p => p.Id == productId)).Stock);
            var moves = await db.StockMoves.Where(m => m.ProductId == productId).ToListAsync();
            Assert.Contains(moves, m => m.Delta == 2m && m.Qty == 2m && m.Reason == "credit-note");
        }
    }

    [Theory]
    [InlineData("tax-invoice", "INV-")]
    [InlineData("proforma", "EST-")]
    [InlineData("bill-of-supply", "BOS-")]
    [InlineData("composition", "COMP-")]
    [InlineData("credit-note", "CN-")]
    [InlineData("delivery-challan", "DC-")]
    public async Task InvoiceCreate_UsesDefaultPrefixForType(string type, string prefix)
    {
        await SetupAuth();
        var res = await PostBill(new
        {
            invoiceType = type,
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } }
        });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonBillResponse>();
        Assert.StartsWith(prefix, body!.InvoiceNumber);
    }

    [Fact]
    public async Task CounterComp_FillsGapFromSavedCompositionNumbers()
    {
        await SetupAuth();
        var seeded = await PostBill(new
        {
            invoiceNumber = "COMP/2026-27/0002",
            invoiceType = "composition",
            items = new[] { new { quantity = 1m, rate = 1m, taxPercent = 0m } }
        });
        seeded.EnsureSuccessStatusCode();

        var peek = await _client.GetFromJsonAsync<JsonElement>("/api/meta/counter_COMP");
        Assert.Equal("0", peek.GetProperty("value").GetString());
        Assert.EndsWith("0001", peek.GetProperty("next").GetString());
    }

    [Theory]
    [InlineData("bill-of-supply")]
    [InlineData("composition")]
    [InlineData("delivery-challan")]
    public async Task NoGstTypes_ForceZeroTax(string type)
    {
        await SetupAuth();
        var res = await PostBill(new
        {
            invoiceType = type,
            showGST = true,
            profileState = "Maharashtra",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 1m, rate = 100m, taxPercent = 18m } }
        });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonBillResponse>();
        Assert.Equal(0m, body!.Cgst);
        Assert.Equal(0m, body.Sgst);
        Assert.Equal(0m, body.Igst);
        Assert.Equal(0m, body.TotalTaxAmount);
        Assert.Equal(100m, body.Total);
    }

    [Fact]
    public async Task Create_RejectsUnknownStateAndStateGstinMismatch()
    {
        await SetupAuth();
        var unknown = await PostBill(new
        {
            profileState = "Atlantis",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 18m } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        // "29" is Karnataka, "Maharashtra" is 27: the calculator would otherwise pick the wrong tax split.
        var mismatch = await PostBill(new
        {
            profileState = "Maharashtra",
            profileGstin = "29ABCDE1234F1Z5",
            clientState = "Maharashtra",
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 18m } }
        });
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
    }

    [Fact]
    public async Task ActiveInvoiceNumber_HasUniqueIndex()
    {
        await using var db = NewDb();
        var index = db.Model.FindEntityType(typeof(Invoice))!.GetIndexes()
            .Single(i => i.Properties.Any(p => p.Name == nameof(Invoice.InvoiceNumber)));
        Assert.True(index.IsUnique);
        Assert.Equal("[IsTrashed] = 0", index.GetFilter());
    }

    [Fact]
    public async Task Overwrite_SoftTrashesPreviousInsteadOfSecondActive()
    {
        await SetupAuth();
        var productId = await CreateProduct("Overwrite Widget", 100m);
        const string number = "PIPE-OVERWRITE-SOFT";
        var payload = new
        {
            invoiceNumber = number,
            items = new[] { new { productId = productId.ToString(), quantity = 3m, rate = 10m, taxPercent = 0m } }
        };
        (await PostBill(payload)).EnsureSuccessStatusCode();
        (await PostJson("/api/bills?overwrite=1", payload)).EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.Invoices.IgnoreQueryFilters().Where(i => i.InvoiceNumber == number).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, i => !i.IsTrashed);
        Assert.Single(rows, i => i.IsTrashed);
        // One active sale of 3 units remains; the replaced invoice's stock is returned.
        Assert.Equal(97m, (await db.Products.SingleAsync(p => p.Id == productId)).Stock);
        var moves = await db.StockMoves.Where(m => m.ProductId == productId).ToListAsync();
        Assert.Contains(moves, m => m.Delta == 3m && m.Reason == "trash");
        Assert.Equal(2, moves.Count(m => m.Delta == -3m && m.Reason == "sale"));
    }

    [Fact]
    public async Task Restore_RejectsWhenActiveNumberAlreadyExists()
    {
        await SetupAuth();
        const string number = "PIPE-RESTORE-CONFLICT";
        var payload = new
        {
            invoiceNumber = number,
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } }
        };
        (await PostBill(payload)).EnsureSuccessStatusCode();
        (await PostJson("/api/bills?overwrite=1", payload)).EnsureSuccessStatusCode();

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var trashed = await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.InvoiceNumber == number && i.IsTrashed);
            var res = await _client.PostAsync($"/api/trash/{trashed.Id}/restore", null);
            Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        }
    }

    [Fact]
    public async Task FinancialPost_ReplaysSavedInvoiceForSameKey()
    {
        await SetupAuth();
        const string key = "idem-invoice-1";
        var payload = new
        {
            invoiceNumber = "PIPE-IDEM-1",
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } }
        };
        var first = await PostJson("/api/bills", payload, key);
        var second = await PostJson("/api/bills", payload, key);
        first.EnsureSuccessStatusCode();
        second.EnsureSuccessStatusCode();
        var a = await first.Content.ReadFromJsonAsync<JsonElement>();
        var b = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.GetProperty("id").GetString(), b.GetProperty("id").GetString());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Single(db.Invoices.IgnoreQueryFilters().Where(i => i.InvoiceNumber == "PIPE-IDEM-1"));
        Assert.Equal(1, await db.FinancialCommands.CountAsync(c => c.Kind == "invoice"));
        Assert.DoesNotContain(key, (await db.FinancialCommands.SingleAsync()).KeyHash);
    }

    [Fact]
    public async Task FinancialPosts_ExpenseAndPurchaseReplay()
    {
        await SetupAuth();
        var expense = new { description = "Tea", amount = 10m, gstAmount = 0m, gstPercent = 0m };
        var purchase = new
        {
            supplierName = "Acme",
            items = new[] { new { name = "Widget", quantity = 1m, rate = 10m, taxPercent = 0m } }
        };
        var e1 = await PostJson("/api/expenses", expense, "idem-expense-1");
        var e2 = await PostJson("/api/expenses", expense, "idem-expense-1");
        var p1 = await PostJson("/api/purchases", purchase, "idem-purchase-1");
        var p2 = await PostJson("/api/purchases", purchase, "idem-purchase-1");
        e1.EnsureSuccessStatusCode();
        e2.EnsureSuccessStatusCode();
        p1.EnsureSuccessStatusCode();
        p2.EnsureSuccessStatusCode();
        Assert.Equal((await e1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString(),
                     (await e2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());
        Assert.Equal((await p1.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString(),
                     (await p2.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Expenses.CountAsync());
        Assert.Equal(1, await db.Purchases.CountAsync());
        Assert.Equal(2, await db.FinancialCommands.CountAsync());
    }

    [Theory]
    [InlineData("/api/bills")]
    [InlineData("/api/expenses")]
    [InlineData("/api/purchases")]
    public async Task FinancialPost_RequiresIdempotencyKey(string url)
    {
        await SetupAuth();
        object payload = url switch
        {
            "/api/bills" => new { items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } } },
            "/api/expenses" => new { description = "Tea", amount = 10m },
            _ => new { supplierName = "Acme", items = new[] { new { name = "Widget", quantity = 1m, rate = 10m } } }
        };
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(payload) };
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"invoice-index-{Guid.NewGuid():N}").Options);

    [Fact]
    public async Task DuplicateInvoiceNumber_ConflictUnlessOverwrite()
    {
        await SetupAuth();
        var payload = new
        {
            invoiceNumber = "PIPE-DUP-1",
            items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } }
        };
        (await PostBill(payload)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Conflict, (await PostBill(payload)).StatusCode);
        var overwrite = await PostJson("/api/bills?overwrite=1", payload);
        if (!overwrite.IsSuccessStatusCode)
            throw new Exception($"Overwrite failed ({overwrite.StatusCode}): {await overwrite.Content.ReadAsStringAsync()}");
    }

    [Fact]
    public async Task CounterCn_FillsGapAndAdvancesAfterReservation()
    {
        await SetupAuth();
        var seeded = await PostBill(new
        {
            invoiceNumber = "CN/2026-27/0002",
            invoiceType = "credit-note",
            items = new[] { new { quantity = 1m, rate = 1m, taxPercent = 0m } }
        });
        seeded.EnsureSuccessStatusCode();

        var peek = await _client.GetFromJsonAsync<JsonElement>("/api/meta/counter_CN");
        Assert.Equal("0", peek.GetProperty("value").GetString());
        Assert.EndsWith("0001", peek.GetProperty("next").GetString());

        var reserve = await _client.PostAsJsonAsync("/api/meta/counter_CN/increment", new { });
        reserve.EnsureSuccessStatusCode();
        var reserved = await reserve.Content.ReadFromJsonAsync<JsonElement>();
        var reservedNumber = reserved.GetProperty("value").GetString();

        var created = await PostBill(new
        {
            invoiceNumber = reservedNumber,
            invoiceType = "credit-note",
            items = new[] { new { quantity = 1m, rate = 1m, taxPercent = 0m } }
        });
        created.EnsureSuccessStatusCode();

        var after = await _client.GetFromJsonAsync<JsonElement>("/api/meta/counter_CN");
        Assert.Equal("2", after.GetProperty("value").GetString());
        Assert.EndsWith("0003", after.GetProperty("next").GetString());
    }

    [Fact]
    public async Task List_FiltersBySearchAndStatus()
    {
        await SetupAuth();
        (await PostBill(new { invoiceNumber = "FILTER-ALPHA-1", clientName = "Alpha Traders", items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } } })).EnsureSuccessStatusCode();
        (await PostBill(new { invoiceNumber = "FILTER-BETA-2", clientName = "Beta Stores", items = new[] { new { quantity = 1m, rate = 10m, taxPercent = 0m } } })).EnsureSuccessStatusCode();

        var alpha = await _client.GetFromJsonAsync<JsonElement>("/api/bills?search=alpha");
        Assert.Equal(1, alpha.GetProperty("totalCount").GetInt32());
        Assert.Equal("FILTER-ALPHA-1", alpha.GetProperty("items")[0].GetProperty("invoiceNumber").GetString());

        var paid = await _client.GetFromJsonAsync<JsonElement>("/api/bills?status=paid");
        Assert.Equal(0, paid.GetProperty("totalCount").GetInt32());

        var open = await _client.GetFromJsonAsync<JsonElement>("/api/bills?status=open");
        Assert.Equal(2, open.GetProperty("totalCount").GetInt32());

        var unpaid = await _client.GetFromJsonAsync<JsonElement>("/api/bills?status=unpaid");
        Assert.Equal(2, unpaid.GetProperty("totalCount").GetInt32());
    }

    private Task<HttpResponseMessage> PostBill(object payload) => PostJson("/api/bills", payload);

    private Task<HttpResponseMessage> PostJson(string url, object payload, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(payload) };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", key ?? Guid.NewGuid().ToString());
        return _client.SendAsync(request);
    }

    private async Task<Guid> CreateProduct(string name, decimal stock)
    {
        var res = await _client.PostAsJsonAsync("/api/products", new { name, hsn = "1234", rate = 10m, taxPercent = 0m, stock, unit = "Nos" });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonProductResponse>();
        return body!.Id;
    }

    private async Task SetupAuth()
    {
        const string uname = "owner_it";
        await _client.PostAsJsonAsync("/api/auth/setup", new { username = uname, password = "password123", email = uname + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = uname, password = "password123" });
        if (!login.IsSuccessStatusCode)
            throw new Exception($"Login failed ({login.StatusCode}): {await login.Content.ReadAsStringAsync()}");
        var body = await login.Content.ReadFromJsonAsync<JsonLoginResponse>();
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", body?.AccessToken ?? "");
    }

    private sealed class JsonProductResponse { public Guid Id { get; set; } }
    private sealed class JsonLoginResponse { public string AccessToken { get; set; } = ""; }
    private sealed class JsonBillResponse
    {
        public string InvoiceNumber { get; set; } = "";
        public decimal Cgst { get; set; }
        public decimal Sgst { get; set; }
        public decimal Igst { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal Total { get; set; }
    }
}
