using System.Security.Cryptography;
using System.Text;
using HarishERP.Application.Abstractions;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HarishERP.Api.Services;

/// <summary>
/// Builds tenant alerts, stores them once per dedupe key and pushes them to the
/// subscribed devices of this tenant. Push delivery is best-effort; the stored
/// notification is the source of truth shown in the app.
/// </summary>
public sealed class NotificationService(
    AppDbContext db,
    IWebPushSender sender,
    INtfySender ntfy,
    IEmailSender email,
    IOptions<NotificationOptions> options,
    ILogger<NotificationService> logger)
{
    public const string KindPaymentDue = "payment-due";
    public const string KindStock = "stock";
    public const string KindSummary = "summary";
    public const string KindDelivery = "delivery";

    // One rule run at a time per API instance; the unique DedupeKey is the DB guard.
    private static readonly SemaphoreSlim RunLock = new(1, 1);

    private readonly NotificationOptions _options = options.Value;

    public bool IsPushConfigured => sender.IsConfigured;

    public bool IsNtfyConfigured => ntfy.IsConfigured;

    public Task<List<NotificationDto>> ListAsync(int take, CancellationToken ct) =>
        db.Notifications.AsNoTracking()
            .OrderByDescending(n => n.SentAtUtc)
            .Take(Math.Clamp(take, 1, 200))
            .Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Url, n.SentAtUtc))
            .ToListAsync(ct);

    public async Task<List<PushSubscriptionDto>> ListSubscriptionsAsync(string userId, CancellationToken ct) =>
        await db.PushSubscriptions.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Select(s => new PushSubscriptionDto(s.Id, s.Endpoint, s.UserAgent, s.CreatedAtUtc))
            .ToListAsync(ct);

    public async Task<(PushSubscriptionDto? Subscription, string? Error)> RegisterAsync(
        string userId, RegisterPushSubscriptionRequest request, string userAgent, CancellationToken ct)
    {
        var endpoint = request.Endpoint?.Trim() ?? "";
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || endpoint.Length > 4096)
            return (null, "Push endpoint must be an https URL");
        var p256dh = request.Keys?.P256dh?.Trim() ?? "";
        var auth = request.Keys?.Auth?.Trim() ?? "";
        if (p256dh.Length is 0 or > 256 || auth.Length is 0 or > 256)
            return (null, "Push subscription keys are required");

        var hash = Hash(endpoint);
        var existing = await db.PushSubscriptions.SingleOrDefaultAsync(s => s.EndpointHash == hash, ct);
        if (existing is not null)
        {
            // Same browser re-registering (possibly after a different user signed in).
            existing.UserId = userId;
            existing.P256dh = p256dh;
            existing.Auth = auth;
            existing.UserAgent = userAgent;
            existing.Endpoint = endpoint;
            await db.SaveChangesAsync(ct);
            return (ToDto(existing), null);
        }

        var count = await db.PushSubscriptions.CountAsync(s => s.UserId == userId, ct);
        if (count >= 5) return (null, "Too many notification devices for this user");

        var subscription = new PushSubscription
        {
            UserId = userId,
            Endpoint = endpoint,
            EndpointHash = hash,
            P256dh = p256dh,
            Auth = auth,
            UserAgent = userAgent.Length > 300 ? userAgent[..300] : userAgent
        };
        db.PushSubscriptions.Add(subscription);
        await db.SaveChangesAsync(ct);
        return (ToDto(subscription), null);
    }

    public async Task<bool> DeleteSubscriptionAsync(Guid id, string userId, CancellationToken ct)
    {
        var subscription = await db.PushSubscriptions.SingleOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (subscription is null) return false;
        db.PushSubscriptions.Remove(subscription);
        await db.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PushSendResult> SendTestAsync(string userId, CancellationToken ct)
    {
        var subscriptions = await db.PushSubscriptions.Where(s => s.UserId == userId).ToListAsync(ct);
        if (subscriptions.Count == 0 && !ntfy.IsConfigured)
            throw new InvalidOperationException("No notification device is registered for this user");
        var notification = new Notification
        {
            Kind = "test",
            DedupeKey = $"test:{userId}:{Guid.NewGuid():N}",
            Title = "HarishERP test notification",
            Body = "Notifications are working on this device.",
            Url = "/settings"
        };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(ct);
        var gone = await DeliverAsync(notification, subscriptions, ct);
        return new PushSendResult(Math.Max(0, subscriptions.Count - gone.Count), gone.Count);
    }

    /// <summary>Used by the on-demand endpoint and the scheduler.</summary>
    public async Task<List<NotificationDto>> RunRulesAsync(
        bool includeDue, bool includeStock, bool includeSummary, CancellationToken ct)
    {
        await RunLock.WaitAsync(ct);
        try
        {
            var created = new List<Notification>();
            if (includeDue) await AddDueReminderAsync(created, ct);
            if (includeStock) await AddStockAlertAsync(created, ct);
            if (includeSummary) await AddDailySummaryAsync(created, ct);
            await db.SaveChangesAsync(ct);

            var subscriptions = await db.PushSubscriptions.ToListAsync(ct);
            if (created.Count > 0 && (subscriptions.Count > 0 || ntfy.IsConfigured))
            {
                var gone = new List<string>();
                foreach (var notification in created)
                    gone.AddRange(await DeliverAsync(notification, subscriptions, ct));
                if (gone.Count > 0)
                {
                    var stale = subscriptions.Where(s => gone.Contains(s.Endpoint)).ToList();
                    db.PushSubscriptions.RemoveRange(stale);
                    await db.SaveChangesAsync(ct);
                }
            }

            return created.Select(n => new NotificationDto(n.Id, n.Kind, n.Title, n.Body, n.Url, n.SentAtUtc)).ToList();
        }
        finally
        {
            RunLock.Release();
        }
    }

    /// <summary>Called after a delivery status change; never fails the caller.</summary>
    public async Task NotifyDeliveryAsync(Guid deliveryId, string invoiceNumber, string status, CancellationToken ct)
    {
        // shortcut: the delivery write waits for best-effort push to every device;
        // move this to an outbox if push latency ever matters for the desk.
        try
        {
            var dedupe = $"delivery:{deliveryId}:{status}";
            if (await db.Notifications.AnyAsync(n => n.DedupeKey == dedupe, ct)) return;
            var label = string.IsNullOrWhiteSpace(invoiceNumber) ? "A delivery" : $"Invoice {invoiceNumber}";
            var notification = new Notification
            {
                Kind = KindDelivery,
                DedupeKey = dedupe,
                Title = "Delivery update",
                Body = $"{label} is now {status}.",
                Url = "/deliveries"
            };
            db.Notifications.Add(notification);
            await db.SaveChangesAsync(ct);
            var subscriptions = await db.PushSubscriptions.ToListAsync(ct);
            if (subscriptions.Count > 0 || ntfy.IsConfigured) await DeliverAsync(notification, subscriptions, ct);
        }
        catch (Exception ex)
        {
            // Log the type only; push exceptions can carry the endpoint token.
            logger.LogWarning("Delivery notification failed ({ErrorType})", ex.GetType().Name);
        }
    }

    public DateTime LocalNow()
    {
        var zone = FindTimeZone();
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone);
    }

    /// <summary>Runs the daily windows; safe to call repeatedly, dedupe keys stop repeats.</summary>
    public async Task TickAsync(CancellationToken ct)
    {
        var local = LocalNow();
        if (local.Hour == _options.DueReminderHour)
            await RunRulesAsync(includeDue: true, includeStock: true, includeSummary: false, ct);
        if (local.Hour == _options.DailySummaryHour)
            await RunRulesAsync(includeDue: false, includeStock: false, includeSummary: true, ct);
    }

    private TimeZoneInfo FindTimeZone()
    {
        foreach (var id in new[] { _options.TimeZoneId, "Asia/Kolkata" })
        {
            if (string.IsNullOrWhiteSpace(id)) continue;
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.Utc;
    }

    private async Task AddDueReminderAsync(List<Notification> created, CancellationToken ct)
    {
        var today = LocalNow().Date;
        var overdue = await db.Invoices.AsNoTracking()
            .Where(i => !i.IsTrashed && i.DueDate != null && i.DueDate < today
                && i.PaymentStatus.ToLower() != "paid")
            .Select(i => new { i.DueDate, Amount = i.NetReceivable > 0 ? i.NetReceivable : i.Total })
            .ToListAsync(ct);
        if (overdue.Count == 0) return;

        var rows = overdue
            .Select(i => new DueRow(i.Amount, (today - i.DueDate!.Value.Date).Days))
            .ToList();
        var total = rows.Sum(r => r.Amount);
        var oldest = overdue.Min(i => i.DueDate!.Value).Date;
        var body = $"{rows.Count} invoice{(rows.Count == 1 ? "" : "s")} past due, {Money(total)} outstanding. "
            + $"1-30d {Bucket(rows, d => d <= 30)}; 31-60d {Bucket(rows, d => d is > 30 and <= 60)}; "
            + $"61-90d {Bucket(rows, d => d is > 60 and <= 90)}; 90+d {Bucket(rows, d => d > 90)}. "
            + $"Oldest due {oldest:dd MMM yyyy}.";

        var isNew = await AddIfNewAsync(created, KindPaymentDue, $"due:{today:yyyyMMdd}", "Payment due", body,
            "/invoices?status=open", ct);
        if (isNew)
            await TryEmailDigestAsync($"Payment due: {rows.Count} invoice{(rows.Count == 1 ? "" : "s")} overdue", body, ct);
    }

    private static string Bucket(List<DueRow> rows, Func<int, bool> match)
    {
        var matched = rows.Where(r => match(r.Days)).ToList();
        return $"{matched.Count} ({Money(matched.Sum(r => r.Amount))})";
    }

    private readonly record struct DueRow(decimal Amount, int Days);

    private static string Money(decimal amount) => "₹" + amount.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Best effort: an SMTP outage must not cost the in-app reminder.</summary>
    private async Task TryEmailDigestAsync(string subject, string body, CancellationToken ct)
    {
        if (!email.IsConfigured) return;
        try
        {
            var to = await db.BusinessProfiles.AsNoTracking()
                .Select(p => p.Email).FirstOrDefaultAsync(ct);
            if (string.IsNullOrWhiteSpace(to)) return;
            await email.SendAsync(to, $"HarishERP — {subject}", body + Environment.NewLine + Environment.NewLine
                + "Open the invoice list in HarishERP and filter by Outstanding.", ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning("Due-reminder email failed ({ErrorType})", ex.GetType().Name);
        }
    }

    private async Task AddStockAlertAsync(List<Notification> created, CancellationToken ct)
    {
        var today = LocalNow().Date;
        var lowStock = await db.Products.CountAsync(p => p.Stock <= p.MinStock, ct);
        var batches = await db.ProductBatches.AsNoTracking()
            .Where(b => b.ExpiryDate != null && b.AvailableQty > 0 && !b.Blocked && !b.Quarantined)
            .Select(b => new { b.ProductId, b.ExpiryDate })
            .ToListAsync(ct);
        if (batches.Count == 0 && lowStock == 0) return;

        var warningDays = await db.Products.AsNoTracking()
            .Select(p => new { p.Id, p.WarningDays })
            .ToDictionaryAsync(p => p.Id, p => p.WarningDays > 0 ? p.WarningDays : 30, ct);
        var expired = 0;
        var expiring = 0;
        foreach (var batch in batches)
        {
            var days = (batch.ExpiryDate!.Value.Date - today).Days;
            if (days < 0) expired++;
            else if (days <= warningDays.GetValueOrDefault(batch.ProductId, 30)) expiring++;
        }

        await AddIfNewAsync(created, KindStock, $"stock:{today:yyyyMMdd}", "Stock and expiry",
            $"{lowStock} product{(lowStock == 1 ? "" : "s")} at or below minimum stock; {expired} expired and {expiring} near-expiry batch{(expired + expiring == 1 ? "" : "es")}.",
            "/expiry", ct);
    }

    private async Task AddDailySummaryAsync(List<Notification> created, CancellationToken ct)
    {
        var today = LocalNow().Date;
        var invoices = await db.Invoices.AsNoTracking().CountAsync(i => !i.IsTrashed && i.InvoiceDate == today, ct);
        var receipts = await db.Receipts.AsNoTracking().CountAsync(r => r.Date == today, ct);
        if (invoices == 0 && receipts == 0) return;
        var unpaid = await db.Invoices.AsNoTracking().CountAsync(i => !i.IsTrashed && i.PaymentStatus.ToLower() != "paid", ct);

        await AddIfNewAsync(created, KindSummary, $"summary:{today:yyyyMMdd}", "Daily summary",
            $"Today: {invoices} invoice{(invoices == 1 ? "" : "s")}, {receipts} receipt{(receipts == 1 ? "" : "s")}. {unpaid} invoice{(unpaid == 1 ? "" : "s")} unpaid overall.",
            "/reports", ct);
    }

    private async Task<bool> AddIfNewAsync(List<Notification> created, string kind, string dedupeKey,
        string title, string body, string url, CancellationToken ct)
    {
        if (await db.Notifications.AnyAsync(n => n.DedupeKey == dedupeKey, ct)) return false;
        var notification = new Notification { Kind = kind, DedupeKey = dedupeKey, Title = title, Body = body, Url = url };
        db.Notifications.Add(notification);
        created.Add(notification);
        return true;
    }

    private async Task<List<string>> DeliverAsync(Notification notification, List<PushSubscription> subscriptions, CancellationToken ct)
    {
        if (ntfy.IsConfigured)
        {
            try { await ntfy.PublishAsync(notification.Title, notification.Body, notification.Kind, notification.Url, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Log the type only; ntfy exceptions can carry the topic token.
                logger.LogWarning("ntfy notification failed ({ErrorType})", ex.GetType().Name);
            }
        }

        var targets = subscriptions
            .Select(s => new WebPushTarget(s.Endpoint, s.P256dh, s.Auth))
            .ToList();
        // Web Push Topic is capped at 32 URL-safe chars, so use the short kind, not the dedupe key.
        var result = await sender.SendAsync(targets, notification.Title, notification.Body, notification.Url, notification.Kind, ct);
        return result.GoneEndpoints.ToList();
    }

    private static PushSubscriptionDto ToDto(PushSubscription s) =>
        new(s.Id, s.Endpoint, s.UserAgent, s.CreatedAtUtc);

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
}
