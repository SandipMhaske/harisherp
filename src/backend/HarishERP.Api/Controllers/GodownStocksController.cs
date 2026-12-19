using HarishERP.Api.Authorization;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/godown-stock")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("godowns")]
public sealed class GodownStocksController : ControllerBase
{
    private readonly AppDbContext _db;
    public GodownStocksController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<GodownStock>>> List([FromQuery] Guid? godownId, [FromQuery] Guid? productId, [FromQuery] Guid? branchId, CancellationToken ct)
    {
        var q = _db.GodownStocks.AsQueryable();
        if (godownId.HasValue) q = q.Where(s => s.GodownId == godownId.Value);
        if (productId.HasValue) q = q.Where(s => s.ProductId == productId.Value);
        if (branchId.HasValue) q = q.Where(s => s.BranchId == branchId.Value);
        return Ok(await q.ToListAsync(ct));
    }

    [HttpPost]
    public async Task<ActionResult<GodownStock>> Upsert([FromBody] GodownStock req, CancellationToken ct)
    {
        if (req.GodownId == Guid.Empty || req.ProductId == Guid.Empty)
            return BadRequest(new { error = "godownId and productId are required" });
        if (req.Quantity < 0)
            return BadRequest(new { error = "quantity cannot be negative" });
        var quantity = Math.Round(req.Quantity, 3);

        var existing = await _db.GodownStocks.FirstOrDefaultAsync(s => s.GodownId == req.GodownId && s.ProductId == req.ProductId && s.BranchId == req.BranchId, ct);
        if (existing is null)
        {
            var row = new GodownStock { GodownId = req.GodownId, ProductId = req.ProductId, BranchId = req.BranchId, Quantity = quantity };
            _db.GodownStocks.Add(row);
            await _db.SaveChangesAsync(ct);
            return Ok(row);
        }
        existing.Quantity = quantity;
        await _db.SaveChangesAsync(ct);
        return Ok(existing);
    }
}