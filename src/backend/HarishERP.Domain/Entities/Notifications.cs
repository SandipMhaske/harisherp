using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

/// <summary>
/// A user-visible alert. Stored so the same daily alert is not pushed twice
/// and so the app can show a history even when push delivery is unavailable.
/// </summary>
public sealed class Notification : BaseEntity
{
    public string Kind { get; set; } = string.Empty; // payment-due | stock | summary | delivery
    public string DedupeKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string Url { get; set; } = "/";
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Browser/PWA push subscription. EndpointHash is a SHA-256 hex digest so the
/// unique index stays inside SQL Server's key length while the raw endpoint
/// remains available for delivery.
/// </summary>
public sealed class PushSubscription : BaseEntity
{
    public string UserId { get; set; } = string.Empty;
    public string Endpoint { get; set; } = string.Empty;
    public string EndpointHash { get; set; } = string.Empty;
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string UserAgent { get; set; } = string.Empty;
}
