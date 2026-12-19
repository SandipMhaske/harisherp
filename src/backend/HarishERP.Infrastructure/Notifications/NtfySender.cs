using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using HarishERP.Application.Abstractions;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HarishERP.Infrastructure.Notifications;

public sealed class NtfySender(
    HttpClient http,
    IOptions<NtfyOptions> options,
    ILogger<NtfySender> logger,
    ITenantContext tenant) : INtfySender
{
    public bool IsConfigured
    {
        get
        {
            var value = options.Value;
            if (string.IsNullOrWhiteSpace(value.Topic)) return false;
            return Uri.TryCreate((value.Server ?? "").Trim().TrimEnd('/'), UriKind.Absolute, out var uri)
                && uri.Scheme is "http" or "https";
        }
    }

    public async Task PublishAsync(string title, string body, string tag, string? url = null, CancellationToken ct = default)
    {
        if (!IsConfigured) return;
        try
        {
            var value = options.Value;
            var server = (value.Server ?? "").Trim().TrimEnd('/');
            var payload = JsonSerializer.Serialize(new
            {
                topic = ResolveTopic(value.Topic.Trim()),
                title,
                message = body,
                tags = string.IsNullOrWhiteSpace(tag) ? null : new[] { tag },
                click = ResolveClickUrl(url)
            });
            using var request = new HttpRequestMessage(HttpMethod.Post, server);
            request.Content = new StringContent(payload, Encoding.UTF8, "application/json");
            if (!string.IsNullOrWhiteSpace(value.Token))
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", value.Token.Trim());

            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                logger.LogWarning("ntfy publish failed with status {StatusCode}", (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            // Log the type only; exception messages can carry the topic token.
            logger.LogWarning("ntfy publish failed ({ErrorType})", ex.GetType().Name);
        }
    }

    /// <summary>Namespace per tenant; a shared ntfy topic would leak alerts across tenants.</summary>
    private string ResolveTopic(string baseTopic)
    {
        var tenantKey = SanitizeTopicSegment(tenant.TenantKey);
        return tenantKey.Length == 0 ? baseTopic : $"{baseTopic}-{tenantKey}";
    }

    private string? ResolveClickUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (Uri.TryCreate(url, UriKind.Absolute, out var absolute)
            && absolute.Scheme is "http" or "https")
            return absolute.ToString();

        var baseUrl = options.Value.BaseUrl?.Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl)
            || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme is not ("http" or "https"))
            return null;

        var combined = new Uri(baseUri, url).ToString();
        return Uri.TryCreate(combined, UriKind.Absolute, out var result)
            && result.Scheme is "http" or "https" ? result.ToString() : null;
    }

    private static string SanitizeTopicSegment(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "";
        var chars = value.Trim().Select(c =>
            c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-' ? c : '-').ToArray();
        return new string(chars);
    }
}
