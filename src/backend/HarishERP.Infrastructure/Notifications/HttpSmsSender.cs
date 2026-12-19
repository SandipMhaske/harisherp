using HarishERP.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HarishERP.Infrastructure.Notifications;

public sealed class HttpSmsSender(IOptions<SmsOptions> options, ILogger<HttpSmsSender> logger, IHttpClientFactory httpClientFactory) : ISmsSender
{
    private readonly SmsOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public async Task SendAsync(string phoneNumber, string message, CancellationToken ct = default)
    {
        if (!_options.IsConfigured) throw new InvalidOperationException("Sms:ApiUrl and Sms:ApiKey are required");
        if (string.IsNullOrWhiteSpace(phoneNumber)) throw new ArgumentException("Phone number required", nameof(phoneNumber));

        using var client = httpClientFactory.CreateClient("sms");
        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            { "apikey", _options.ApiKey },
            { "numbers", phoneNumber },
            { "message", message },
            { "sender", string.IsNullOrWhiteSpace(_options.Sender) ? "HarishERP" : _options.Sender }
        });

        using var response = await client.PostAsync(_options.ApiUrl, content, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            logger.LogWarning("SMS send failed {Status}: {Body}", (int)response.StatusCode, body);
            throw new InvalidOperationException($"SMS provider returned {(int)response.StatusCode}");
        }
        logger.LogInformation("SMS sent to {Phone}", phoneNumber);
    }
}
