using System.Security.Claims;
using HarishERP.Api.Services;
using HarishERP.Application.Abstractions;
using HarishERP.Application.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationsController(
    NotificationService notifications,
    IOptions<NotificationOptions> options) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<NotificationDto>>> List([FromQuery] int take = 50, CancellationToken ct = default) =>
        Ok(await notifications.ListAsync(take, ct));

    [HttpGet("vapid-public-key")]
    public IActionResult VapidPublicKey() =>
        Ok(new { publicKey = notifications.IsPushConfigured ? options.Value.VapidPublicKey : "" });

    [HttpGet("ntfy-status")]
    public IActionResult NtfyStatus() =>
        Ok(new { configured = notifications.IsNtfyConfigured });

    [HttpGet("subscriptions")]
    public async Task<ActionResult<List<PushSubscriptionDto>>> Subscriptions(CancellationToken ct) =>
        Ok(await notifications.ListSubscriptionsAsync(CurrentUserId, ct));

    [HttpPost("subscriptions")]
    public async Task<ActionResult<PushSubscriptionDto>> Register(
        [FromBody] RegisterPushSubscriptionRequest request, CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest(new { error = "No authenticated user" });
        var (subscription, error) = await notifications.RegisterAsync(
            userId, request, Request.Headers.UserAgent.ToString(), ct);
        if (error is not null) return BadRequest(new { error });
        return Created($"/api/notifications/subscriptions/{subscription!.Id}", subscription);
    }

    [HttpDelete("subscriptions/{id:guid}")]
    public async Task<IActionResult> DeleteSubscription(Guid id, CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest(new { error = "No authenticated user" });
        return await notifications.DeleteSubscriptionAsync(id, userId, ct) ? NoContent() : NotFound();
    }

    [HttpPost("test")]
    public async Task<ActionResult<PushSendResult>> Test(CancellationToken ct)
    {
        var userId = CurrentUserId;
        if (string.IsNullOrWhiteSpace(userId)) return BadRequest(new { error = "No authenticated user" });
        if (!notifications.IsPushConfigured && !notifications.IsNtfyConfigured)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = "push-not-configured" });
        try
        {
            return Ok(await notifications.SendTestAsync(userId, ct));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }

    [HttpPost("run")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult> Run(CancellationToken ct)
    {
        var created = await notifications.RunRulesAsync(includeDue: true, includeStock: true, includeSummary: true, ct);
        return Ok(new { created });
    }

    private string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.Identity?.Name ?? string.Empty;
}
