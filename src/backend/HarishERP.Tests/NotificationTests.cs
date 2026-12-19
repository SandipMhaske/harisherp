using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Application.Abstractions;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HarishERP.Tests;

public sealed class NotificationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public NotificationTests(WebApplicationFactory<Program> factory)
    {
        var dbName = $"notifications-{Guid.NewGuid():N}";
        _factory = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Email:Host"] = "smtp.test.invalid",
                ["Email:From"] = "erp@example.invalid"
            }));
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
                s.RemoveAll<IWebPushSender>();
                s.AddSingleton<IWebPushSender, FakePushSender>();
                s.RemoveAll<IEmailSender>();
                s.AddSingleton<IEmailSender, FakeEmailSender>();
            });
        });
    }

    private async Task<HttpClient> SignedInClientAsync()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/setup", new
        {
            username = $"notify_{Guid.NewGuid():N}",
            password = "password123",
            email = "owner@example.com",
            name = "Owner"
        });
        res.EnsureSuccessStatusCode();
        var body = await res.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", body.GetProperty("accessToken").GetString());
        return client;
    }

    [Fact]
    public async Task RegisterSubscription_ValidatesAndStores()
    {
        var client = await SignedInClientAsync();
        var bad = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint = "http://not-https.example/sub",
            keys = new { p256dh = "k", auth = "a" }
        });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var ok = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint = "https://push.example.test/sub/1",
            keys = new { p256dh = "p256dh-key", auth = "auth-key" }
        });
        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        var body = await ok.Content.ReadFromJsonAsync<SubscriptionResponse>();
        Assert.NotNull(body);
        Assert.Equal("https://push.example.test/sub/1", body!.Endpoint);
    }

    [Fact]
    public async Task RunRules_CreatesDueStockAndSummaryAlertsOnce()
    {
        var client = await SignedInClientAsync();
        await SeedAsync();

        var first = await client.PostAsync("/api/notifications/run", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var firstBody = await first.Content.ReadFromJsonAsync<RunResponse>();
        Assert.NotNull(firstBody);
        Assert.Contains(firstBody!.Created, n => n.Kind == "payment-due");
        Assert.Contains(firstBody.Created, n => n.Kind == "stock");
        Assert.Contains(firstBody.Created, n => n.Kind == "summary");
        var due = Assert.Single(firstBody.Created, n => n.Kind == "payment-due");
        Assert.Contains("2 invoices past due", due.Body); // the trashed overdue invoice is ignored
        Assert.Contains("1-30d 1", due.Body);
        Assert.Contains("31-60d 1", due.Body);
        Assert.Contains("status=open", due.Url);

        var second = await client.PostAsync("/api/notifications/run", null);
        var secondBody = await second.Content.ReadFromJsonAsync<RunResponse>();
        Assert.NotNull(secondBody);
        Assert.Empty(secondBody!.Created); // dedupe keys prevent repeats
    }

    [Fact]
    public async Task DeliveryStatusChange_CreatesDeliveryAlert()
    {
        var client = await SignedInClientAsync();
        await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint = $"https://push.example.test/delivery/{Guid.NewGuid():N}",
            keys = new { p256dh = "p256dh-key", auth = "auth-key" }
        });
        var person = await (await client.PostAsJsonAsync("/api/delivery-persons", new { name = "Ravi" }))
            .Content.ReadFromJsonAsync<PersonResponse>();
        var created = await (await client.PostAsJsonAsync("/api/deliveries", new
        {
            invoiceNumber = "INV-1",
            clientName = "Acme",
            totalAmount = 100m,
            deliveryPersonId = person!.Id,
            status = "pending"
        })).Content.ReadFromJsonAsync<DeliveryResponse>();

        var put = await client.PutAsJsonAsync($"/api/deliveries/{created!.Id}", new { status = "delivered" });
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var alert = await db.Notifications.FirstOrDefaultAsync(n => n.Kind == "delivery" && n.Body.Contains("delivered"));
        Assert.NotNull(alert);
        Assert.Contains("delivered", alert!.Body);
        Assert.Contains("delivery", FakePushSender.Tags);
        Assert.All(FakePushSender.Tags, tag => Assert.True(tag.Length <= 32));
    }

    [Fact]
    public async Task DueDigest_EmailsTheProfileOncePerDay()
    {
        FakeEmailSender.Sent.Clear();
        var client = await SignedInClientAsync();
        await SeedAsync();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.BusinessProfiles.Add(new BusinessProfile { BusinessName = "Due Co", Email = "owner@example.com" });
            await db.SaveChangesAsync();
        }

        var first = await client.PostAsync("/api/notifications/run", null);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var sent = Assert.Single(FakeEmailSender.Sent);
        Assert.Equal("owner@example.com", sent.To);
        Assert.Contains("2 invoices overdue", sent.Subject);
        Assert.Contains("31-60d 1", sent.Body);

        await client.PostAsync("/api/notifications/run", null);
        Assert.Single(FakeEmailSender.Sent); // the stored dedupe key stops a second email
    }

    private static DateTime LocalToday()
    {
        try
        {
            return TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time")).Date;
        }
        catch
        {
            return DateTime.UtcNow.Date;
        }
    }

    private async Task SeedAsync()
    {
        var today = LocalToday();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Products.Add(new Product { Id = Guid.NewGuid(), Name = "Low", Stock = 1, MinStock = 5, Unit = "pcs" });
        var productId = Guid.NewGuid();
        db.Products.Add(new Product { Id = productId, Name = "Batchy", Stock = 10, MinStock = 0, WarningDays = 30, Unit = "pcs" });
        db.ProductBatches.Add(new ProductBatch { Id = Guid.NewGuid(), ProductId = productId, BatchNumber = "B1", ExpiryDate = today.AddDays(-1), AvailableQty = 2 });
        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(), InvoiceNumber = "INV-DUE", ClientNameSnapshot = "Due Co",
            InvoiceDate = today, DueDate = today.AddDays(-3),
            PaymentStatus = "Unpaid", Total = 100m
        });
        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(), InvoiceNumber = "INV-TODAY", ClientNameSnapshot = "Today Co",
            InvoiceDate = today, PaymentStatus = "Paid", Total = 50m
        });
        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(), InvoiceNumber = "INV-OLD", ClientNameSnapshot = "Old Co",
            InvoiceDate = today.AddDays(-45), DueDate = today.AddDays(-45),
            PaymentStatus = "Unpaid", Total = 200m
        });
        db.Invoices.Add(new Invoice
        {
            Id = Guid.NewGuid(), InvoiceNumber = "INV-TRASHED", ClientNameSnapshot = "Gone Co",
            InvoiceDate = today, DueDate = today.AddDays(-9), IsTrashed = true,
            PaymentStatus = "Unpaid", Total = 999m
        });
        db.Receipts.Add(new Receipt
        {
            Id = Guid.NewGuid(), ReceiptNo = "RCT-1", ClientName = "Today Co",
            Date = today, Amount = 50m, PaymentMode = "cash"
        });
        await db.SaveChangesAsync();
    }

    private sealed class FakePushSender : IWebPushSender
    {
        public static readonly List<string> Tags = new();
        public bool IsConfigured => true;
        public Task<WebPushResult> SendAsync(IReadOnlyList<WebPushTarget> targets, string title, string body, string url, string tag, CancellationToken ct = default)
        {
            Tags.Add(tag);
            return Task.FromResult(new WebPushResult(Array.Empty<string>()));
        }
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public static readonly List<(string To, string Subject, string Body)> Sent = new();
        public bool IsConfigured => true;
        public Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
        {
            Sent.Add((to, subject, body));
            return Task.CompletedTask;
        }
    }

    private record SubscriptionResponse(Guid Id, string Endpoint);
    private record NotificationResponse(Guid Id, string Kind, string Title, string Body, string Url, DateTime SentAtUtc);
    private record RunResponse(List<NotificationResponse> Created);
    private record PersonResponse(Guid Id, string Name);
    private record DeliveryResponse(Guid Id, string InvoiceNumber, string Status);
}
