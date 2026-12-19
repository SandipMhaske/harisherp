using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public class RecurringGenerationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly string _dbName = $"recurring-{Guid.NewGuid():N}";

    public RecurringGenerationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureServices(s =>
            {
                var type = typeof(AppDbContext);
                var descriptors = s.Where(d =>
                    d.ServiceType == type ||
                    (d.ServiceType.IsGenericType &&
                     (d.ServiceType.GetGenericTypeDefinition() == typeof(DbContextOptions<>) ||
                      d.ServiceType.GetGenericTypeDefinition() == typeof(IDbContextOptionsConfiguration<>)) &&
                     d.ServiceType.GetGenericArguments().Contains(type))).ToList();
                foreach (var d in descriptors) s.Remove(d);
                s.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_dbName));
            });
        });
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task GenerateNow_CreatesInvoiceAndAdvancesTemplate()
    {
        const string uname = "recurring_owner";
        await _client.PostAsJsonAsync("/api/auth/setup", new { username = uname, password = "password123", email = uname + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = uname, password = "password123" });
        login.EnsureSuccessStatusCode();
        var loginBody = await login.Content.ReadFromJsonAsync<JsonElement>();
        _client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginBody.GetProperty("accessToken").GetString());

        var nextDate = DateTime.UtcNow.Date.AddDays(-1);
        var snapshot = JsonSerializer.Serialize(new
        {
            invoiceType = "tax-invoice",
            clientName = "Recurring Client",
            items = new[] { new { name = "Service", quantity = 2m, rate = 100m, taxPercent = 5m } }
        });
        var created = await _client.PostAsJsonAsync("/api/recurring", new
        {
            name = "Monthly service",
            enabled = true,
            frequency = "monthly",
            interval = 1,
            nextDate = nextDate.ToString("yyyy-MM-dd"),
            invoiceSnapshotJson = snapshot
        });
        created.EnsureSuccessStatusCode();
        var template = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = template.GetProperty("id").GetString();

        var generated = await _client.PostAsJsonAsync($"/api/recurring/{id}/generate", new { });
        generated.EnsureSuccessStatusCode();
        var result = await generated.Content.ReadFromJsonAsync<JsonElement>();
        var number = result.GetProperty("invoiceNumber").GetString();
        Assert.StartsWith("INV", number);

        var bills = await _client.GetFromJsonAsync<JsonElement>("/api/bills");
        Assert.Contains(number, bills!.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("invoiceNumber").GetString()));

        var updated = (await _client.GetFromJsonAsync<JsonElement>("/api/recurring"))!
            .EnumerateArray().Single(r => r.GetProperty("id").GetString() == id);
        Assert.Equal(1, updated.GetProperty("occurrences").GetInt32());
        Assert.Equal(nextDate.AddMonths(1).ToString("yyyy-MM-dd"), updated.GetProperty("nextDate").GetString()?[..10]);
    }
}
