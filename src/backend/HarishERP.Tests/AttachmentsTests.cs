using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HarishERP.Api;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HarishERP.Tests;

public sealed class AttachmentsTests : IClassFixture<WebApplicationFactory<Program>>
{
    // Real small files with valid signatures, so the magic-byte check is exercised.
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00];
    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34, 0x0A];

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"harisherp-attachments-{Guid.NewGuid():N}");

    public AttachmentsTests(WebApplicationFactory<Program> factory)
    {
        var dbName = $"attachments-{Guid.NewGuid():N}";
        _factory = factory.WithWebHostBuilder(b =>
        {
            b.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Attachments:Root"] = _root,
                ["Attachments:MaxBytes"] = "1024"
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
            });
        });
        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Upload_Replaces_Downloads_Deletes_AndReportsCount()
    {
        await SignInAsync();
        var invoiceId = await SeedInvoiceAsync();

        var upload = await UploadAsync("invoice", invoiceId, Png, "image/png", "shop-receipt.png");
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var created = await upload.Content.ReadFromJsonAsync<AttachmentResponse>();
        Assert.NotNull(created);
        Assert.Equal("shop-receipt.png", created!.FileName);
        Assert.Equal(Png.Length, created.SizeBytes);

        var list = await _client.GetFromJsonAsync<JsonElement>($"/api/attachments?ownerType=invoice&ownerId={invoiceId}");
        Assert.Equal(created.Id, list.GetProperty("id").GetGuid());

        var bills = await _client.GetFromJsonAsync<JsonElement>("/api/bills");
        Assert.Equal(1, bills.GetProperty("items")[0].GetProperty("attachmentCount").GetInt32());

        var download = await _client.GetAsync($"/api/attachments/{created.Id}/file");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(Png, await download.Content.ReadAsByteArrayAsync());

        // One file per document: the second upload replaces the first and keeps a single row.
        var replace = await UploadAsync("invoice", invoiceId, Pdf, "application/pdf", "signed-pod.pdf");
        Assert.Equal(HttpStatusCode.OK, replace.StatusCode);
        var replaced = await replace.Content.ReadFromJsonAsync<AttachmentResponse>();
        Assert.Equal(created.Id, replaced!.Id);
        Assert.Equal("signed-pod.pdf", replaced.FileName);
        Assert.Single(Directory.GetFiles(Path.Combine(_root, "invoice", invoiceId.ToString("N"))));

        var delete = await _client.DeleteAsync($"/api/attachments/{created.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var empty = await _client.GetAsync($"/api/attachments?ownerType=invoice&ownerId={invoiceId}");
        Assert.Equal(HttpStatusCode.NoContent, empty.StatusCode);
    }

    [Fact]
    public async Task Upload_RejectsOversizeAndMismatchedContent()
    {
        await SignInAsync();
        var invoiceId = await SeedInvoiceAsync();

        var big = new byte[2048];
        Png.CopyTo(big, 0);
        var oversize = await UploadAsync("invoice", invoiceId, big, "image/png", "big.png");
        Assert.Equal(HttpStatusCode.BadRequest, oversize.StatusCode);

        // PDF bytes declared as a PNG image: the header check must catch it.
        var spoofed = await UploadAsync("invoice", invoiceId, Pdf, "image/png", "fake.png");
        Assert.Equal(HttpStatusCode.BadRequest, spoofed.StatusCode);

        var notOwner = await UploadAsync("invoice", Guid.NewGuid(), Png, "image/png", "x.png");
        Assert.Equal(HttpStatusCode.NotFound, notOwner.StatusCode);
    }

    [Fact]
    public async Task Signature_IsStoredSeparatelyFromProof()
    {
        await SignInAsync();
        var deliveryId = await SeedDeliveryAsync();

        var signature = await UploadAsync("signature", deliveryId, Png, "image/png", "pod-signature.png");
        Assert.Equal(HttpStatusCode.OK, signature.StatusCode);

        // Signature and POD photo are separate slots on the same delivery.
        var proof = await UploadAsync("delivery", deliveryId, Pdf, "application/pdf", "pod.pdf");
        Assert.Equal(HttpStatusCode.OK, proof.StatusCode);

        var signatureRow = await _client.GetFromJsonAsync<JsonElement>($"/api/attachments?ownerType=signature&ownerId={deliveryId}");
        Assert.Equal("pod-signature.png", signatureRow.GetProperty("fileName").GetString());
        var proofRow = await _client.GetFromJsonAsync<JsonElement>($"/api/attachments?ownerType=delivery&ownerId={deliveryId}");
        Assert.Equal("pod.pdf", proofRow.GetProperty("fileName").GetString());
    }

    private async Task SignInAsync()
    {
        var uname = $"attach_{Guid.NewGuid():N}";
        await _client.PostAsJsonAsync("/api/auth/setup", new { username = uname, password = "password123", email = uname + "@b.com", name = "Owner" });
        var login = await _client.PostAsJsonAsync("/api/auth/login", new { username = uname, password = "password123" });
        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
    }

    private async Task<Guid> SeedInvoiceAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var invoice = new Invoice { InvoiceNumber = $"ATT-{Guid.NewGuid():N}", ClientNameSnapshot = "Attach Co", Total = 100m };
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();
        return invoice.Id;
    }

    private async Task<Guid> SeedDeliveryAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var delivery = new Delivery { InvoiceNumber = $"DEL-{Guid.NewGuid():N}", ClientName = "Attach Co", TotalAmount = 100m };
        db.Deliveries.Add(delivery);
        await db.SaveChangesAsync();
        return delivery.Id;
    }

    private Task<HttpResponseMessage> UploadAsync(string ownerType, Guid ownerId, byte[] bytes, string contentType, string fileName)
    {
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", fileName);
        return _client.PostAsync($"/api/attachments?ownerType={ownerType}&ownerId={ownerId}", form);
    }

    private sealed class AttachmentResponse
    {
        public Guid Id { get; set; }
        public string FileName { get; set; } = "";
        public long SizeBytes { get; set; }
    }

    private sealed class LoginResponse { public string AccessToken { get; set; } = ""; }
}
