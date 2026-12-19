namespace HarishERP.Application.DTOs;

public record NotificationDto(Guid Id, string Kind, string Title, string Body, string Url, DateTime SentAtUtc);

public record PushSubscriptionDto(Guid Id, string Endpoint, string UserAgent, DateTime CreatedAtUtc);

public record RegisterPushSubscriptionRequest(string Endpoint, PushSubscriptionKeys? Keys);

public record PushSubscriptionKeys(string P256dh, string Auth);

public record PushSendResult(int Sent, int Gone);
