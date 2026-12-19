namespace HarishERP.Application.Abstractions;

public sealed class SmsOptions
{
    public string ApiUrl { get; set; } = string.Empty; // e.g. https://api.textlocal.in/send/
    public string ApiKey { get; set; } = string.Empty;
    public string Sender { get; set; } = "HarishERP";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiUrl) && !string.IsNullOrWhiteSpace(ApiKey);
}

public interface ISmsSender
{
    bool IsConfigured { get; }
    Task SendAsync(string phoneNumber, string message, CancellationToken ct = default);
}
