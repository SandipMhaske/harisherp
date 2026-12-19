using HarishERP.Api.Authorization;
using HarishERP.Api.Services;
using HarishERP.Application.Abstractions;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Identity;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/deliveries")]
[Authorize]
[RequireModule("delivery")]
public sealed class DeliveriesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly NotificationService _notifications;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ISmsSender _sms;
    public DeliveriesController(AppDbContext db, NotificationService notifications, UserManager<ApplicationUser> users, ISmsSender sms)
    { _db = db; _notifications = notifications; _users = users; _sms = sms; }

    private static readonly Dictionary<string, string[]> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["pending"] = ["assigned", "picked-up", "out-for-delivery", "in-transit", "delivered", "partially-delivered", "failed", "cancelled"], // legacy
        ["ready-for-dispatch"] = ["assigned", "batched", "cancelled"],
        ["ready-for-delivery"] = ["assigned", "out-for-delivery", "cancelled"],
        ["batched"] = ["assigned", "dispatched", "cancelled"],
        ["assigned"] = ["picked-up", "out-for-delivery", "in-transit", "cancelled", "failed"],
        ["picked-up"] = ["out-for-delivery", "in-transit", "failed", "returned"],
        ["dispatched"] = ["in-transit", "picked-up", "failed", "returned"],
        ["out-for-delivery"] = ["arrived", "delivered", "partially-delivered", "failed", "returned", "in-transit"],
        ["in-transit"] = ["arrived", "delivered", "partially-delivered", "failed", "returned"],
        ["arrived"] = ["delivered", "partially-delivered", "failed", "returned"],
        ["failed"] = ["assigned", "out-for-delivery", "returned", "cancelled", "reattempt-required"],
        ["reattempt-required"] = ["assigned", "out-for-delivery", "cancelled"],
        ["partially-delivered"] = ["delivered", "returned", "closed"],
        ["delivered"] = ["closed"],
        ["returned"] = ["closed"],
        ["cancelled"] = [],
        ["closed"] = [],
    };

    private static bool CanTransition(string from, string to)
    {
        if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase)) return true;
        return Allowed.TryGetValue(from, out var next) && next.Contains(to, StringComparer.OrdinalIgnoreCase);
    }

    private async Task<DeliveryPerson?> MyDriverAsync(CancellationToken ct)
    {
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        if (uid.Length == 0) return null;
        var user = await _users.FindByIdAsync(uid);
        if (user?.EmployeeId is not Guid empId) return null;
        return await _db.DeliveryPersons.FirstOrDefaultAsync(x => x.EmployeeId == empId && x.Active, ct);
    }

    private static DeliveryDto ToDto(Delivery d) => new(
        d.Id, d.BillId, d.InvoiceNumber, d.ClientName, d.TotalAmount, d.DeliveryPersonId, d.DeliveryPersonName,
        d.OutDate, d.Note, d.Status, d.Purpose, d.PaymentOutcome, d.CollectedAmount, d.SettledAt,
        d.ClientPhone, d.DeliveryAddress, d.PaymentMode, d.AssignedAt, d.PickedUpAt, d.DeliveredAt,
        d.FailureReason, d.RecipientName, d.ProofNote, d.OtpVerified,
        d.DeliveryLat, d.DeliveryLng, d.DeliveryLat.HasValue || d.DeliveryLng.HasValue ? d.UpdatedAtUtc : null);

    [HttpGet]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<List<DeliveryDto>>> List(CancellationToken ct) =>
        Ok(await _db.Deliveries.OrderByDescending(d => d.CreatedAtUtc).Select(d => ToDto(d)).ToListAsync(ct));

    [HttpGet("my")]
    public async Task<ActionResult<List<DeliveryDto>>> My(CancellationToken ct)
    {
        var me = await MyDriverAsync(ct);
        if (me is null) return Ok(new List<DeliveryDto>());
        var rows = await _db.Deliveries.Where(d => d.DeliveryPersonId == me.Id)
            .OrderByDescending(d => d.CreatedAtUtc).Select(d => ToDto(d)).ToListAsync(ct);
        return Ok(rows);
    }

    [HttpGet("my/dashboard")]
    public async Task<IActionResult> MyDashboard(CancellationToken ct)
    {
        var me = await MyDriverAsync(ct);
        if (me is null) return Ok(new { assigned = 0, pending = 0, delivered = 0, failed = 0, codCollected = 0m, driverName = (string?)null, linked = false });
        var q = _db.Deliveries.Where(d => d.DeliveryPersonId == me.Id);
        var rows = await q.Select(d => new { d.Status, d.CollectedAmount, d.TotalAmount }).ToListAsync(ct);
        var pending = rows.Count(x => x.Status is not ("delivered" or "closed" or "cancelled" or "returned"));
        var delivered = rows.Count(x => x.Status is "delivered" or "closed");
        var failed = rows.Count(x => x.Status is "failed" or "returned");
        var cod = rows.Sum(x => x.CollectedAmount);
        var codPending = rows.Where(x => x.Status is "delivered" or "partially-delivered" or "closed").Sum(x => x.TotalAmount - x.CollectedAmount);
        return Ok(new { assigned = rows.Count, pending, delivered, failed, codCollected = cod, codPending, driverName = me.Name, linked = true });
    }

    [HttpGet("summary")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<IActionResult> Summary(CancellationToken ct)
    {
        var today = DateTime.UtcNow.Date;
        var rows = await _db.Deliveries.Select(d => new { d.Status, d.TotalAmount, d.CollectedAmount, d.CreatedAtUtc, d.OutDate }).ToListAsync(ct);
        return Ok(new {
            total = rows.Count,
            ready = rows.Count(x => x.Status == "ready-for-delivery" || x.Status == "ready-for-dispatch"),
            inTransit = rows.Count(x => x.Status is "out-for-delivery" or "in-transit" or "arrived" or "picked-up" or "dispatched"),
            delivered = rows.Count(x => x.Status is "delivered" or "closed"),
            failed = rows.Count(x => x.Status is "failed" or "returned"),
            today = rows.Count(x => (x.OutDate ?? x.CreatedAtUtc).Date == today),
            codCollected = rows.Sum(x => x.CollectedAmount),
            codPending = rows.Where(x => x.Status is "delivered" or "partially-delivered" or "closed").Sum(x => x.TotalAmount - x.CollectedAmount)
        });
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<DeliveryDto>> Get(Guid id, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        return d is null ? NotFound() : Ok(ToDto(d));
    }

    [HttpPost]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<DeliveryDto>> Create([FromBody] CreateDeliveryRequest req, CancellationToken ct)
    {
        var d = new Delivery
        {
            BillId = req.BillId,
            InvoiceNumber = req.InvoiceNumber ?? "",
            ClientName = req.ClientName ?? "",
            ClientPhone = req.ClientPhone ?? "",
            DeliveryAddress = req.DeliveryAddress ?? "",
            TotalAmount = req.TotalAmount,
            DeliveryPersonId = req.DeliveryPersonId,
            DeliveryPersonName = req.DeliveryPersonName ?? "",
            OutDate = req.OutDate,
            Note = req.Note ?? "",
            Status = req.Status ?? "ready-for-delivery",
            Purpose = req.Purpose ?? "delivery",
            PaymentMode = req.PaymentMode ?? ""
        };
        if (d.DeliveryPersonId.HasValue) d.AssignedAt = DateTime.UtcNow;
        _db.Deliveries.Add(d);
        await _db.SaveChangesAsync(ct);
        await _notifications.NotifyDeliveryAsync(d.Id, d.InvoiceNumber, d.Status, ct);
        return Ok(ToDto(d));
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<ActionResult<DeliveryDto>> Update(Guid id, [FromBody] UpdateDeliveryRequest req, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        var previousStatus = d.Status;
        if (req.DeliveryPersonId is not null) { d.DeliveryPersonId = req.DeliveryPersonId; d.AssignedAt ??= DateTime.UtcNow; }
        if (req.DeliveryPersonName is not null) d.DeliveryPersonName = req.DeliveryPersonName;
        if (req.OutDate is not null) d.OutDate = req.OutDate;
        if (req.Note is not null) d.Note = req.Note;
        if (req.ClientPhone is not null) d.ClientPhone = req.ClientPhone;
        if (req.DeliveryAddress is not null) d.DeliveryAddress = req.DeliveryAddress;
        if (req.PaymentMode is not null) d.PaymentMode = req.PaymentMode;
        if (req.FailureReason is not null) d.FailureReason = req.FailureReason;
        if (req.RecipientName is not null) d.RecipientName = req.RecipientName;
        if (req.ProofNote is not null) d.ProofNote = req.ProofNote;
        if (req.DeliveryLat is not null) d.DeliveryLat = req.DeliveryLat;
        if (req.DeliveryLng is not null) d.DeliveryLng = req.DeliveryLng;
        if (req.Status is not null)
        {
            if (!CanTransition(d.Status, req.Status)) return BadRequest(new { error = $"Cannot move delivery from {d.Status} to {req.Status}." });
            d.Status = req.Status;
            if (d.Status == "picked-up") d.PickedUpAt ??= DateTime.UtcNow;
            if (d.Status is "delivered" or "partially-delivered") d.DeliveredAt ??= DateTime.UtcNow;
        }
        if (req.Purpose is not null) d.Purpose = req.Purpose;
        if (req.PaymentOutcome is not null) d.PaymentOutcome = req.PaymentOutcome;
        if (req.CollectedAmount is not null) d.CollectedAmount = req.CollectedAmount.Value;
        if (req.SettledAt is not null) d.SettledAt = req.SettledAt;
        await _db.SaveChangesAsync(ct);
        if (!string.Equals(previousStatus, d.Status, StringComparison.Ordinal))
            await _notifications.NotifyDeliveryAsync(d.Id, d.InvoiceNumber, d.Status, ct);
        return Ok(ToDto(d));
    }

    [HttpPost("{id:guid}/accept")]
    public async Task<ActionResult<DeliveryDto>> Accept(Guid id, CancellationToken ct) => await SetStatusForDriver(id, "out-for-delivery", ct);
    [HttpPost("{id:guid}/arrive")]
    public async Task<ActionResult<DeliveryDto>> Arrive(Guid id, CancellationToken ct) => await SetStatusForDriver(id, "arrived", ct);
    [HttpPost("{id:guid}/fail")]
    public async Task<ActionResult<DeliveryDto>> Fail(Guid id, [FromBody] FailRequest req, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        if (!CanTransition(d.Status, "failed")) return BadRequest(new { error = $"Cannot move delivery from {d.Status} to failed." });
        d.Status = "failed"; d.FailureReason = req.Reason ?? ""; d.ProofNote = req.Note ?? d.ProofNote;
        await _db.SaveChangesAsync(ct);
        await _notifications.NotifyDeliveryAsync(d.Id, d.InvoiceNumber, d.Status, ct);
        return Ok(ToDto(d));
    }

    private async Task<ActionResult<DeliveryDto>> SetStatusForDriver(Guid id, string status, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        if (!CanTransition(d.Status, status)) return BadRequest(new { error = $"Cannot move delivery from {d.Status} to {status}." });
        d.Status = status;
        if (status == "picked-up") d.PickedUpAt ??= DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _notifications.NotifyDeliveryAsync(d.Id, d.InvoiceNumber, d.Status, ct);
        return Ok(ToDto(d));
    }

    [HttpPost("{id:guid}/otp/generate")]
    public async Task<IActionResult> GenerateOtp(Guid id, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();
        d.OtpHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));
        d.OtpExpiresAtUtc = DateTime.UtcNow.AddMinutes(10);
        d.OtpAttempts = 0;
        d.OtpVerified = false;
        var phone = string.IsNullOrWhiteSpace(d.ClientPhone) ? null : d.ClientPhone.Trim();
        string delivery = "manual/no-sms-provider";
        string? smsError = null;
        if (_sms.IsConfigured && !string.IsNullOrWhiteSpace(phone))
        {
            try
            {
                await _sms.SendAsync(phone, $"HarishERP delivery OTP for {d.InvoiceNumber}: {code}. Valid 10 min.", ct);
                delivery = "sms";
            }
            catch (Exception ex)
            {
                delivery = "sms-failed";
                smsError = ex.Message;
            }
        }
        await _db.SaveChangesAsync(ct);
        var payload = new Dictionary<string, object?> { ["expiresAtUtc"] = d.OtpExpiresAtUtc, ["delivery"] = delivery, ["smsConfigured"] = _sms.IsConfigured };
        // Return the code only when no SMS was actually sent (manual fallback) so delivery can still complete.
        if (delivery != "sms") payload["otp"] = code;
        if (smsError is not null) payload["smsError"] = smsError;
        return Ok(payload);
    }

    [HttpPost("{id:guid}/otp/verify")]
    public async Task<IActionResult> VerifyOtp(Guid id, [FromBody] OtpVerifyRequest req, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        if (d.OtpVerified) return Ok(new { verified = true });
        if (string.IsNullOrWhiteSpace(d.OtpHash) || d.OtpExpiresAtUtc is null) return BadRequest(new { error = "OTP not generated." });
        if (DateTime.UtcNow > d.OtpExpiresAtUtc) return BadRequest(new { error = "OTP expired." });
        if (d.OtpAttempts >= 5) return BadRequest(new { error = "OTP attempts exceeded." });
        d.OtpAttempts++;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((req.Code ?? "").Trim())));
        if (!string.Equals(hash, d.OtpHash, StringComparison.OrdinalIgnoreCase))
        {
            await _db.SaveChangesAsync(ct);
            return BadRequest(new { error = "Invalid OTP." });
        }
        d.OtpVerified = true;
        await _db.SaveChangesAsync(ct);
        return Ok(new { verified = true });
    }

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        _db.Deliveries.Remove(d);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/location")]
    public async Task<IActionResult> ReportLocation(Guid id, [FromBody] LocationPingRequest req, CancellationToken ct)
    {
        if (req.Lat is null || req.Lng is null) return BadRequest(new { error = "lat/lng required." });
        if (req.Lat is < -90 or > 90 || req.Lng is < -180 or > 180) return BadRequest(new { error = "Invalid coordinates." });
        var d = await _db.Deliveries.FindAsync(new object[] { id }, ct);
        if (d is null) return NotFound();
        var me = await MyDriverAsync(ct);
        if (me is not null && d.DeliveryPersonId != me.Id) return Forbid();
        d.DeliveryLat = req.Lat;
        d.DeliveryLng = req.Lng;
        await _db.SaveChangesAsync(ct);
        return Ok(new { ok = true });
    }

    [HttpGet("active-locations")]
    [Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver,Manager")]
    public async Task<IActionResult> ActiveLocations(CancellationToken ct)
    {
        var rows = await _db.Deliveries.AsNoTracking()
            .Where(d => d.DeliveryLat != null && d.DeliveryLng != null && !new[] { "delivered","closed","cancelled" }.Contains(d.Status))
            .OrderByDescending(d => d.UpdatedAtUtc)
            .Select(d => new { d.Id, d.InvoiceNumber, d.ClientName, d.DeliveryPersonName, d.Status, lat = d.DeliveryLat, lng = d.DeliveryLng, updatedAtUtc = d.UpdatedAtUtc })
            .Take(200).ToListAsync(ct);
        return Ok(rows);
    }

    public record OtpVerifyRequest(string? Code);
    public record FailRequest(string? Reason, string? Note);
    public record LocationPingRequest(double? Lat, double? Lng);
}


