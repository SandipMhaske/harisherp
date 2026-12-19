using HarishERP.Api.Authorization;
using HarishERP.Application.Common;
using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api/stock-moves")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
[RequireModule("inventory")]
public sealed class StockMovesController : ControllerBase
{
    private readonly AppDbContext _db;
    public StockMovesController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<ActionResult<List<StockMoveDto>>> List([FromQuery] Guid? branchId, CancellationToken ct)
    {
        var q = _db.StockMoves.AsQueryable();
        if (branchId.HasValue) q = q.Where(s => s.BranchId == branchId.Value);
        return Ok(await q.OrderByDescending(s => s.Date)
            .Select(s => new StockMoveDto(s.Id, s.ProductId, s.Type, s.FromGodown, s.ToGodown, s.Godown, s.Delta, s.Qty, s.Reason, s.Note, s.Date, s.BranchId)).ToListAsync(ct));
    }

    [HttpPost]
    public async Task<ActionResult<StockMoveDto>> Create([FromBody] CreateStockMoveRequest req, CancellationToken ct)
    {
        if (req.ProductId == Guid.Empty) return BadRequest(new { error = "productId is required" });
        var type = req.Type ?? "adjustment";
        if (type is not ("transfer" or "adjustment")) return BadRequest(new { error = "type must be transfer|adjustment" });
        var qty = req.Qty != 0 ? Math.Abs(req.Qty) : Math.Abs(req.Delta);
        if (qty <= 0) return BadRequest(new { error = "qty must be > 0" });

        var s = new StockMove
        {
            ProductId = req.ProductId,
            BranchId = req.BranchId,
            Type = type,
            FromGodown = req.FromGodown,
            ToGodown = req.ToGodown,
            Godown = req.Godown,
            Delta = req.Delta,
            Qty = qty,
            Reason = req.Reason ?? "",
            Note = req.Note ?? "",
            Date = req.Date ?? DateTime.UtcNow.Date
        };
        _db.StockMoves.Add(s);
        await _db.SaveChangesAsync(ct);
        return Ok(new StockMoveDto(s.Id, s.ProductId, s.Type, s.FromGodown, s.ToGodown, s.Godown, s.Delta, s.Qty, s.Reason, s.Note, s.Date, s.BranchId));
    }
}
