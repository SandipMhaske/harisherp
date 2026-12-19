using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/crm")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("clients")]
public sealed class CrmController : ControllerBase
{
    private static readonly string[] LeadStatuses = ["new", "contacted", "qualified", "proposal", "won", "lost"];
    private static readonly string[] OpportunityStages = ["prospect", "proposal", "negotiation", "won", "lost"];
    private readonly AppDbContext _db;
    public CrmController(AppDbContext db) => _db = db;

    [HttpGet("leads")] public async Task<IActionResult> Leads(CancellationToken ct) => Ok(await _db.CrmLeads.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("leads")]
    public async Task<IActionResult> CreateLead([FromBody] CrmLead req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Lead name is required." });
        var status = (req.Status ?? "new").Trim().ToLowerInvariant();
        if (!LeadStatuses.Contains(status)) return BadRequest(new { error = "Status must be new, contacted, qualified, proposal, won or lost." });
        var lead = new CrmLead
        {
            Name = req.Name.Trim(),
            Company = (req.Company ?? "").Trim(),
            Phone = (req.Phone ?? "").Trim(),
            Email = (req.Email ?? "").Trim(),
            Status = status,
            Source = (req.Source ?? "").Trim(),
            Notes = (req.Notes ?? "").Trim()
        };
        _db.CrmLeads.Add(lead);
        await _db.SaveChangesAsync(ct);
        return Ok(lead);
    }

    [HttpGet("opportunities")] public async Task<IActionResult> Opps(CancellationToken ct) => Ok(await _db.CrmOpportunities.OrderByDescending(x => x.CreatedAtUtc).ToListAsync(ct));

    [HttpPost("opportunities")]
    public async Task<IActionResult> CreateOpp([FromBody] CrmOpportunity req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { error = "Opportunity title is required." });
        if (req.Amount < 0) return BadRequest(new { error = "Amount cannot be negative." });
        var stage = (req.Stage ?? "prospect").Trim().ToLowerInvariant();
        if (!OpportunityStages.Contains(stage)) return BadRequest(new { error = "Stage must be prospect, proposal, negotiation, won or lost." });
        var opp = new CrmOpportunity
        {
            LeadId = req.LeadId,
            ClientId = req.ClientId,
            Title = req.Title.Trim(),
            Amount = Math.Round(req.Amount, 2),
            Stage = stage,
            CloseDate = req.CloseDate?.Date
        };
        _db.CrmOpportunities.Add(opp);
        await _db.SaveChangesAsync(ct);
        return Ok(opp);
    }

    [HttpPut("leads/{id:guid}")]
    public async Task<IActionResult> UpdateLead(Guid id, [FromBody] CrmLead req, CancellationToken ct)
    {
        var lead = await _db.CrmLeads.FindAsync([id], ct);
        if (lead is null) return NotFound();
        if (req.Status is not null)
        {
            var status = req.Status.Trim().ToLowerInvariant();
            if (!LeadStatuses.Contains(status)) return BadRequest(new { error = "Status must be new, contacted, qualified, proposal, won or lost." });
            lead.Status = status;
        }
        if (req.Name is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Lead name is required." });
            lead.Name = req.Name.Trim();
        }
        lead.Company = req.Company ?? lead.Company;
        lead.Phone = req.Phone ?? lead.Phone;
        lead.Email = req.Email ?? lead.Email;
        lead.Source = req.Source ?? lead.Source;
        lead.Notes = req.Notes ?? lead.Notes;
        await _db.SaveChangesAsync(ct);
        return Ok(lead);
    }

    [HttpPut("opportunities/{id:guid}")]
    public async Task<IActionResult> UpdateOpp(Guid id, [FromBody] CrmOpportunity req, CancellationToken ct)
    {
        var opp = await _db.CrmOpportunities.FindAsync([id], ct);
        if (opp is null) return NotFound();
        if (req.Amount < 0) return BadRequest(new { error = "Amount cannot be negative." });
        if (req.Stage is not null)
        {
            var stage = req.Stage.Trim().ToLowerInvariant();
            if (!OpportunityStages.Contains(stage)) return BadRequest(new { error = "Stage must be prospect, proposal, negotiation, won or lost." });
            opp.Stage = stage;
        }
        if (req.Title is not null)
        {
            if (string.IsNullOrWhiteSpace(req.Title)) return BadRequest(new { error = "Opportunity title is required." });
            opp.Title = req.Title.Trim();
        }
        opp.Amount = Math.Round(req.Amount, 2);
        opp.CloseDate = req.CloseDate?.Date ?? opp.CloseDate;
        await _db.SaveChangesAsync(ct);
        return Ok(opp);
    }
}
