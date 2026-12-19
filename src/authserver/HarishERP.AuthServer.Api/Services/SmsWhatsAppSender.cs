using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net;

namespace HarishERP.AuthServer.Services;

public interface ISMSSender
{
    Task SendSmsAsync(string phoneNumber, string message);
}

public class SmsSender : ISMSSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<SmsSender> _logger;

    public SmsSender(IConfiguration config, ILogger<SmsSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendSmsAsync(string phoneNumber, string message)
    {
        var apiKey = _config["Sms:ApiKey"];
        var sender = _config["Sms:Sender"];
        var apiUrl = _config["Sms:ApiUrl"];

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("SMS not configured. Would send to {Phone}: {Message}", phoneNumber, message);
            return;
        }
        if (string.IsNullOrWhiteSpace(apiUrl) || string.IsNullOrWhiteSpace(sender))
            throw new InvalidOperationException("Sms:ApiUrl and Sms:Sender must be configured when Sms:ApiKey is set.");

        try
        {
            using var client = new HttpClient();
            var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                { "apikey", apiKey },
                { "numbers", phoneNumber },
                { "message", message },
                { "sender", sender }
            });

            var response = await client.PostAsync(apiUrl, content);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("SMS sent to {Phone}", phoneNumber);
            }
            else
            {
                _logger.LogWarning("SMS failed to {Phone}: {StatusCode}", phoneNumber, response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS to {Phone}", phoneNumber);
        }
    }
}

public interface IWhatsAppSender
{
    Task SendWhatsAppAsync(string countryCode, string phoneNumber, string message);
}

public class WhatsAppSender : IWhatsAppSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<WhatsAppSender> _logger;

    public WhatsAppSender(IConfiguration config, ILogger<WhatsAppSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task SendWhatsAppAsync(string countryCode, string phoneNumber, string message)
    {
        var apiUrl = _config["WhatsApp:ApiUrl"];
        if (string.IsNullOrWhiteSpace(apiUrl))
        {
            _logger.LogWarning("WhatsApp not configured. Would send to {Country}{Phone}: {Message}", countryCode, phoneNumber, message);
            return;
        }

        try
        {
            var url = apiUrl
                .Replace("{TWODIGITCOUNTRYCODE}", countryCode)
                .Replace("{MOBILENUMBER}", phoneNumber)
                .Replace("{MESSAGE}", Uri.EscapeDataString(message));

            using var client = new HttpClient();
            var response = await client.GetAsync(url);
            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("WhatsApp sent to {Country}{Phone}", countryCode, phoneNumber);
            }
            else
            {
                _logger.LogWarning("WhatsApp failed to {Country}{Phone}: {StatusCode}", countryCode, phoneNumber, response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send WhatsApp to {Country}{Phone}", countryCode, phoneNumber);
        }
    }
}