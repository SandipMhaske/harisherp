namespace HarishERP.Application.Abstractions;

public sealed record WebPushTarget(string Endpoint, string P256dh, string Auth);

public sealed record WebPushResult(IReadOnlyList<string> GoneEndpoints);

public interface IWebPushSender
{
    bool IsConfigured { get; }
    Task<WebPushResult> SendAsync(
        IReadOnlyList<WebPushTarget> targets,
        string title,
        string body,
        string url,
        string tag,
        CancellationToken ct = default);
}

public sealed class NotificationOptions
{
    public string VapidPublicKey { get; set; } = string.Empty;
    public string VapidPrivateKey { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public int DueReminderHour { get; set; } = 9;
    public int DailySummaryHour { get; set; } = 20;
    public string TimeZoneId { get; set; } = "India Standard Time";
}
