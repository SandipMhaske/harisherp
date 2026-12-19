using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Domain.Services;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public sealed class ProfileController : ControllerBase
{
    private readonly AppDbContext _db;
    public ProfileController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<BusinessProfileDto>> Get(CancellationToken ct)
    {
        var p = await _db.BusinessProfiles.FirstOrDefaultAsync(ct);
        if (p is null) return Ok(new BusinessProfileDto(Guid.Empty, "", "", "", "", "", "India", "", "", "", "", "", "", "", "", "", ""));
        return Ok(ToDto(p));
    }

    [HttpPost]
    [Authorize(Roles = "Owner,Admin")]
    public async Task<ActionResult<BusinessProfileDto>> Save([FromBody] SaveBusinessProfileRequest req, CancellationToken ct)
    {
        var p = await _db.BusinessProfiles.FirstOrDefaultAsync(ct);
        if (p is null) { p = new BusinessProfile(); _db.BusinessProfiles.Add(p); }
        if (req.BusinessName is not null) p.BusinessName = req.BusinessName;
        if (req.Address is not null) p.Address = req.Address;
        if (req.City is not null) p.City = req.City;
        if (req.Pin is not null) p.Pin = req.Pin;
        if (req.State is not null) p.State = req.State;
        if (req.Country is not null) p.Country = req.Country;
        if (req.Gstin is not null)
        {
            var gstin = GstinValidator.Normalize(req.Gstin);
            if (gstin.Length > 0 && !GstinValidator.IsValid(gstin))
                return BadRequest(new { error = "GSTIN is not valid (15 characters, checksum failed)" });
            p.Gstin = gstin;
        }
        if (req.Pan is not null) p.Pan = req.Pan;
        if (req.Email is not null) p.Email = req.Email;
        if (req.Phone is not null) p.Phone = req.Phone;
        if (req.BankName is not null) p.BankName = req.BankName;
        if (req.AccountNumber is not null) p.AccountNumber = req.AccountNumber;
        if (req.Ifsc is not null) p.Ifsc = req.Ifsc;
        if (req.UpiId is not null) p.UpiId = req.UpiId;
        if (req.Logo is not null) p.Logo = req.Logo;
        if (req.Signature is not null) p.Signature = req.Signature;
        await _db.SaveChangesAsync(ct);
        return Ok(ToDto(p));
    }

    private static BusinessProfileDto ToDto(BusinessProfile p) => new(p.Id, p.BusinessName, p.Address, p.City, p.Pin, p.State, p.Country, p.Gstin, p.Pan, p.Email, p.Phone, p.BankName, p.AccountNumber, p.Ifsc, p.UpiId, p.Logo, p.Signature);
}