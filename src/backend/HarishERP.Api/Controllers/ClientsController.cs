using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/clients")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("clients")]
public sealed class ClientsController : ControllerBase
{
    private readonly AppDbContext _db;
    public ClientsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ClientDto>>> List(
        [FromQuery] string? search = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var q = _db.Clients.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(c => c.Name.ToLower().Contains(s) || c.Phone.Contains(s) || c.Gstin.Contains(s));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new ClientDto(c.Id, c.Name, c.Address, c.City, c.Pin, c.State, c.Country, c.Gstin, c.Email, c.Phone, c.IsSEZ, c.PreferredPaperSize, c.PreferredCurrency, c.AutoPrint, c.Route, c.Group, c.LutNumber, c.LutValidUpto, c.CreditLimit, c.Latitude, c.Longitude))
            .ToListAsync(ct);
        return Ok(new PagedResult<ClientDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize });
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ClientDto>> Get(Guid id, CancellationToken ct)
    {
        var c = await _db.Clients.FindAsync(new object[] { id }, ct);
        if (c is null) return NotFound();
        return Ok(new ClientDto(c.Id, c.Name, c.Address, c.City, c.Pin, c.State, c.Country, c.Gstin, c.Email, c.Phone, c.IsSEZ, c.PreferredPaperSize, c.PreferredCurrency, c.AutoPrint, c.Route, c.Group, c.LutNumber, c.LutValidUpto, c.CreditLimit, c.Latitude, c.Longitude));
    }

    [HttpPost]
    public async Task<ActionResult<ClientDto>> Create([FromBody] CreateClientRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Name)) return BadRequest(new { error = "Name required" });
        var gstin = GstinValidator.Normalize(req.Gstin);
        if (gstin.Length > 0 && !GstinValidator.IsValid(gstin))
            return BadRequest(new { error = "GSTIN is not valid (15 characters, checksum failed)" });
        var c = new Client
        {
            Name = req.Name.Trim(),
            Address = req.Address ?? "",
            City = req.City ?? "",
            Pin = req.Pin ?? "",
            State = req.State ?? "",
            Country = req.Country ?? "India",
            Gstin = gstin,
            Email = req.Email ?? "",
            Phone = req.Phone ?? "",
            IsSEZ = req.IsSEZ,
            PreferredPaperSize = req.PreferredPaperSize ?? "a4",
            PreferredCurrency = req.PreferredCurrency ?? "INR",
            AutoPrint = req.AutoPrint,
            Route = req.Route ?? "",
            Group = string.IsNullOrWhiteSpace(req.Group) ? "Other" : req.Group,
            LutNumber = req.LutNumber ?? "",
            LutValidUpto = req.LutValidUpto,
            CreditLimit = req.CreditLimit,
            Latitude = req.Latitude,
            Longitude = req.Longitude
        };
        _db.Clients.Add(c);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { id = c.Id }, new ClientDto(c.Id, c.Name, c.Address, c.City, c.Pin, c.State, c.Country, c.Gstin, c.Email, c.Phone, c.IsSEZ, c.PreferredPaperSize, c.PreferredCurrency, c.AutoPrint, c.Route, c.Group, c.LutNumber, c.LutValidUpto, c.CreditLimit, c.Latitude, c.Longitude));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ClientDto>> Update(Guid id, [FromBody] UpdateClientRequest req, CancellationToken ct)
    {
        var c = await _db.Clients.FindAsync(new object[] { id }, ct);
        if (c is null) return NotFound();
        if (req.Name is not null) c.Name = req.Name;
        if (req.Address is not null) c.Address = req.Address;
        if (req.City is not null) c.City = req.City;
        if (req.Pin is not null) c.Pin = req.Pin;
        if (req.State is not null) c.State = req.State;
        if (req.Country is not null) c.Country = req.Country;
        if (req.Gstin is not null)
        {
            var gstin = GstinValidator.Normalize(req.Gstin);
            if (gstin.Length > 0 && !GstinValidator.IsValid(gstin))
                return BadRequest(new { error = "GSTIN is not valid (15 characters, checksum failed)" });
            c.Gstin = gstin;
        }
        if (req.Email is not null) c.Email = req.Email;
        if (req.Phone is not null) c.Phone = req.Phone;
        if (req.IsSEZ is not null) c.IsSEZ = req.IsSEZ.Value;
        if (req.PreferredPaperSize is not null) c.PreferredPaperSize = req.PreferredPaperSize;
        if (req.PreferredCurrency is not null) c.PreferredCurrency = req.PreferredCurrency;
        if (req.AutoPrint is not null) c.AutoPrint = req.AutoPrint.Value;
        if (req.Route is not null) c.Route = req.Route;
        if (req.Group is not null) c.Group = req.Group;
        if (req.LutNumber is not null) c.LutNumber = req.LutNumber;
        if (req.LutValidUpto is not null) c.LutValidUpto = req.LutValidUpto;
        if (req.CreditLimit is not null) c.CreditLimit = req.CreditLimit;
        if (req.Latitude is not null) c.Latitude = req.Latitude;
        if (req.Longitude is not null) c.Longitude = req.Longitude;
        await _db.SaveChangesAsync(ct);
        return Ok(new ClientDto(c.Id, c.Name, c.Address, c.City, c.Pin, c.State, c.Country, c.Gstin, c.Email, c.Phone, c.IsSEZ, c.PreferredPaperSize, c.PreferredCurrency, c.AutoPrint, c.Route, c.Group, c.LutNumber, c.LutValidUpto, c.CreditLimit, c.Latitude, c.Longitude));
    }

    [HttpDelete("{id:guid}")]
    
    [Authorize(Roles = "Owner,Admin")]public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var c = await _db.Clients.FindAsync(new object[] { id }, ct);
        if (c is null) return NotFound();
        _db.Clients.Remove(c);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}