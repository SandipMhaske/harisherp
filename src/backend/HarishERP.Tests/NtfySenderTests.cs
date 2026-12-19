using System.Net;
using System.Text.Json;
using HarishERP.Application.Abstractions;
using HarishERP.Infrastructure.Notifications;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HarishERP.Tests;

public sealed class NtfySenderTests
{
    [Fact]
    public void NotConfigured_WhenTopicIsBlank()
    {
        var sender = new NtfySender(new HttpClient(new StubHandler()), Options.Create(new NtfyOptions()), NullLogger<NtfySender>.Instance, new TenantContextStub());
        Assert.False(sender.IsConfigured);
    }

    [Fact]
    public void NotConfigured_WhenServerIsNotAnHttpUrl()
    {
        var sender = new NtfySender(
            new HttpClient(new StubHandler()),
            Options.Create(new NtfyOptions { Server = "not a url", Topic = "alerts" }),
            NullLogger<NtfySender>.Instance, new TenantContextStub());
        Assert.False(sender.IsConfigured);
    }

    [Fact]
    public async Task Publishes_JsonPayload_WithTopicTitleMessageTags_AndBearerToken()
    {
        var handler = new StubHandler();
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Server = "https://ntfy.example/", Topic = "harish-alerts", Token = "secret" }),
            NullLogger<NtfySender>.Instance, new TenantContextStub());

        Assert.True(sender.IsConfigured);
        await sender.PublishAsync("Payment due", "3 invoices past due", KindPaymentDue, null, CancellationToken.None);

        Assert.Equal(HttpMethod.Post, handler.Request!.Method);
        Assert.Equal("https://ntfy.example/", handler.Request.RequestUri!.ToString());
        Assert.Equal("Bearer", handler.Request.Headers.Authorization!.Scheme);
        Assert.Equal("secret", handler.Request.Headers.Authorization!.Parameter);
        Assert.Equal("application/json", handler.Request.Content!.Headers.ContentType!.MediaType);

        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal("harish-alerts", json.RootElement.GetProperty("topic").GetString());
        Assert.Equal("Payment due", json.RootElement.GetProperty("title").GetString());
        Assert.Equal("3 invoices past due", json.RootElement.GetProperty("message").GetString());
        var tags = json.RootElement.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ToList();
        Assert.Equal(new[] { KindPaymentDue }, tags);
    }

    [Fact]
    public async Task Failures_AreSwallowed()
    {
        var handler = new StubHandler { Throw = true };
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Topic = "alerts" }),
            NullLogger<NtfySender>.Instance, new TenantContextStub());

        await sender.PublishAsync("t", "m", "k", null, CancellationToken.None); // must not throw
    }

    [Fact]
    public async Task HttpErrorStatus_DoesNotThrow()
    {
        var handler = new StubHandler { Status = HttpStatusCode.InternalServerError };
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Topic = "alerts" }),
            NullLogger<NtfySender>.Instance, new TenantContextStub());

        await sender.PublishAsync("t", "m", "k", null, CancellationToken.None); // must not throw
    }

    [Fact]
    public async Task Disabled_SendsNothing()
    {
        var handler = new StubHandler();
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Topic = "" }),
            NullLogger<NtfySender>.Instance, new TenantContextStub());

        await sender.PublishAsync("t", "m", "k", null, CancellationToken.None);
        Assert.Null(handler.Request);
    }

    private const string KindPaymentDue = "payment-due";

    [Fact]
    public async Task PublishesClickUrl_ByJoiningRelativeUrlWithBaseUrl()
    {
        var handler = new StubHandler();
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Server = "https://ntfy.example", Topic = "alerts", BaseUrl = "https://erp.example.com" }),
            NullLogger<NtfySender>.Instance,
            new TenantContextStub());

        await sender.PublishAsync("Payment due", "m", "payment-due", "/invoices?status=open", CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal("https://erp.example.com/invoices?status=open", json.RootElement.GetProperty("click").GetString());
    }

    [Fact]
    public async Task PublishesClickUrl_WhenUrlIsAlreadyAbsolute()
    {
        var handler = new StubHandler();
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Server = "https://ntfy.example", Topic = "alerts" }),
            NullLogger<NtfySender>.Instance,
            new TenantContextStub());

        await sender.PublishAsync("Payment due", "m", "payment-due", "https://erp.example.com/invoices", CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal("https://erp.example.com/invoices", json.RootElement.GetProperty("click").GetString());
    }

    [Fact]
    public async Task AddsTenantSuffix_SoTopicsCannotLeakAcrossTenants()
    {
        var handler = new StubHandler();
        var sender = new NtfySender(
            new HttpClient(handler),
            Options.Create(new NtfyOptions { Server = "https://ntfy.example", Topic = "harish-alerts" }),
            NullLogger<NtfySender>.Instance,
            new TenantContextStub("acme"));

        await sender.PublishAsync("t", "m", "k", null, CancellationToken.None);

        using var json = JsonDocument.Parse(handler.Body!);
        Assert.Equal("harish-alerts-acme", json.RootElement.GetProperty("topic").GetString());
    }

    private sealed class TenantContextStub(string? key = null) : ITenantContext
    {
        public string? TenantKey => key;
        public string? BranchId => null;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public HttpRequestMessage? Request;
        public string? Body;
        public bool Throw;
        public HttpStatusCode Status = HttpStatusCode.OK;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            if (Throw) throw new HttpRequestException("boom");
            return new HttpResponseMessage(Status);
        }
    }
}
