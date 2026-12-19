using HarishERP.Api.Authorization;
using System.Text.Json;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = "Owner,Admin,Accountant,Approver")]
[RequireModule("receipts")]
public sealed class ClientCreditsController : ControllerBase
{
    private const decimal Tolerance = 0.005m;
    private const string CreditApplied = "credit-applied";

    private readonly AppDbContext _db;

    public ClientCreditsController(AppDbContext db) { _db = db; }

    [HttpGet("clients/{clientId:guid}/credit")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<IActionResult> GetCredit(Guid clientId, CancellationToken ct)
    {
        var client = await _db.Clients.FindAsync(new object[] { clientId }, ct);
        if (client is null) return NotFound();

        var (_, sources) = await LoadSources(clientId, client.Name, ct);
        return Ok(new
        {
            available = sources.Sum(s => s.Overpaid),
            sources = sources.Select(s => new
            {
                billId = s.Bill.Id,
                invoiceNumber = s.Bill.InvoiceNumber,
                overpaid = s.Overpaid,
                invoiceDate = s.Bill.InvoiceDate
            })
        });
    }

    [HttpPost("invoices/{id:guid}/apply-credit")]
    [Authorize(Roles = "Owner,Admin,Accountant,Approver")]
    public async Task<IActionResult> ApplyCredit(Guid id, [FromBody] ApplyCreditRequest req, CancellationToken ct)
    {
        if (req.Amount <= Tolerance) return BadRequest("Amount must be greater than zero.");

        var target = await _db.Invoices.Include(i => i.Payments).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (target is null) return NotFound();

        var client = target.ClientId.HasValue
            ? await _db.Clients.FindAsync(new object[] { target.ClientId.Value }, ct)
            : null;
        var (_, allSources) = await LoadSources(target.ClientId, client?.Name ?? target.ClientNameSnapshot, ct);
        var sources = allSources.Where(s => s.Bill.Id != target.Id).ToList();
        var available = sources.Sum(s => s.Overpaid);
        var targetPaid = target.Payments.Count == 0 ? target.PaidAmount : target.Payments.Sum(p => p.Amount);
        var outstanding = Math.Max(0, target.Total - targetPaid);
        var amountApplied = Math.Min(req.Amount, Math.Min(available, outstanding));
        if (amountApplied <= Tolerance)
            return BadRequest(available <= Tolerance ? "No credit available for this client." : "Invoice is already settled.");

        var remaining = amountApplied;
        var consumedFrom = new List<ConsumedCredit>();
        foreach (var source in sources)
        {
            if (remaining <= Tolerance) break;
            var take = Math.Min(remaining, source.Overpaid);
            var bill = source.Bill;

            // Imported bills carry paidAmount but no payment rows — materialise it once
            // so the transfer entries and the stored paid amount stay in step.
            if (bill.Payments.Count == 0)
            {
                _db.InvoicePayments.Add(new InvoicePayment
                {
                    InvoiceId = bill.Id,
                    Amount = bill.PaidAmount,
                    PaymentMode = "opening-balance",
                    PaymentDate = bill.InvoiceDate,
                    Notes = "Imported paid amount"
                });
            }

            _db.InvoicePayments.Add(new InvoicePayment
            {
                InvoiceId = bill.Id,
                Amount = -take,
                PaymentMode = "credit-transferred-out",
                CreditTargetBillId = target.Id,
                Notes = "Transferred to " + target.InvoiceNumber,
                PaymentDate = DateTime.UtcNow.Date
            });
            RecomputePaymentState(bill);
            consumedFrom.Add(new ConsumedCredit(bill.Id, bill.InvoiceNumber, take));
            remaining -= take;
        }

        _db.InvoicePayments.Add(new InvoicePayment
        {
            InvoiceId = target.Id,
            Amount = amountApplied,
            PaymentMode = CreditApplied,
            CreditSourceBillIds = JsonSerializer.Serialize(consumedFrom.Select(c => c.BillId)),
            Notes = "Applied from prior overpayment(s) (" + string.Join(", ", consumedFrom.Select(c => c.InvoiceNumber)) + ")",
            PaymentDate = DateTime.UtcNow.Date
        });
        RecomputePaymentState(target);

        await _db.SaveChangesAsync(ct);
        return Ok(new { amountApplied, sources = consumedFrom });
    }

    private async Task<(decimal Available, List<CreditSource> Sources)> LoadSources(
        Guid? clientId, string clientName, CancellationToken ct)
    {
        var name = (clientName ?? "").Trim().ToLowerInvariant();
        var bills = await _db.Invoices.Include(i => i.Payments)
            .Where(i => (clientId.HasValue && i.ClientId == clientId.Value)
                     || (!string.IsNullOrWhiteSpace(name) && i.ClientNameSnapshot.Trim().ToLower() == name))
            .ToListAsync(ct);

        var sources = bills.Select(b => new CreditSource(b, Overpayment(b)))
            .Where(s => s.Overpaid > Tolerance)
            .OrderBy(s => s.Bill.InvoiceDate)
            .ToList();
        return (sources.Sum(s => s.Overpaid), sources);
    }

    // credit-transferred-out consumes the credit; credit-applied is inbound and ignored.
    private static decimal Overpayment(Invoice bill)
    {
        var paid = bill.Payments.Count == 0
            ? bill.PaidAmount
            : bill.Payments.Where(p => p.PaymentMode != CreditApplied).Sum(p => p.Amount);
        return paid - bill.Total;
    }

    private static void RecomputePaymentState(Invoice bill)
    {
        bill.PaidAmount = bill.Payments.Sum(p => p.Amount);
        bill.PaymentStatus = bill.PaidAmount >= bill.Total ? "paid" : bill.PaidAmount > 0 ? "partial" : "unpaid";
    }

    private sealed record CreditSource(Invoice Bill, decimal Overpaid);

    private sealed record ConsumedCredit(Guid BillId, string InvoiceNumber, decimal Amount);
}

public record ApplyCreditRequest(decimal Amount);
