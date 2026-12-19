using System.Net;
using System.Text.Json;
using HarishERP.Application.Abstractions;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace HarishERP.Infrastructure.Notifications;

/// <summary>
/// Thin adapter over Lib.Net.Http.WebPush so the rest of the app does not depend
/// on the push protocol (VAPID signing + aes128gcm encryption) directly.
/// </summary>
public sealed class LibWebPushSender : IWebPushSender
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly PushServiceClient? _client;
    private readonly VapidAuthentication? _authentication;
    private readonly ILogger<LibWebPushSender> _logger;

    public LibWebPushSender(IOptions<NotificationOptions> options, ILogger<LibWebPushSender> logger)
    {
        _logger = logger;
        var configured = options.Value;
        IsConfigured = !string.IsNullOrWhiteSpace(configured.VapidPublicKey)
            && !string.IsNullOrWhiteSpace(configured.VapidPrivateKey)
            && !string.IsNullOrWhiteSpace(configured.Subject);
        if (!IsConfigured) return;

        _authentication = new VapidAuthentication(configured.VapidPublicKey.Trim(), configured.VapidPrivateKey.Trim())
        {
            Subject = configured.Subject.Trim()
        };
        _client = new PushServiceClient
        {
            DefaultAuthentication = _authentication,
            DefaultTimeToLive = 86_400
        };
    }

    public bool IsConfigured { get; }

    public async Task<WebPushResult> SendAsync(
        IReadOnlyList<WebPushTarget> targets,
        string title,
        string body,
        string url,
        string tag,
        CancellationToken ct = default)
    {
        if (!IsConfigured || targets.Count == 0) return new WebPushResult(Array.Empty<string>());

        var gone = new List<string>();
        var payload = JsonSerializer.Serialize(new { title, body, url, tag }, JsonOptions);
        foreach (var target in targets)
        {
            var subscription = new PushSubscription { Endpoint = target.Endpoint };
            subscription.SetKey(PushEncryptionKeyName.P256DH, target.P256dh);
            subscription.SetKey(PushEncryptionKeyName.Auth, target.Auth);
            try
            {
                await _client!.RequestPushMessageDeliveryAsync(
                    subscription,
                    new PushMessage(payload) { Urgency = PushMessageUrgency.High, Topic = tag },
                    _authentication!, ct);
            }
            catch (PushServiceClientException ex) when (ex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                gone.Add(target.Endpoint);
            }
            catch (PushServiceClientException ex)
            {
                // Log only the status: the exception message can contain the endpoint token.
                _logger.LogWarning("Push delivery failed with status {StatusCode}", (int)ex.StatusCode);
            }
            catch (Exception ex)
            {
                // One unreachable device must not stop delivery to the others.
                _logger.LogWarning("Push delivery failed ({ErrorType})", ex.GetType().Name);
            }
        }

        return new WebPushResult(gone);
    }
}
