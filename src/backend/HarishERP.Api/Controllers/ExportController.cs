using HarishERP.Api.Authorization;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Roles = "Owner,Admin")]
public sealed class ExportController : ControllerBase
{
    private readonly AppDbContext _db;
    public ExportController(AppDbContext db) => _db = db;

    [HttpGet("export")]
    [RequirePermission("report.view")]
    public async Task<IActionResult> Export(CancellationToken ct)
    {
        var data = new
        {
            clients = await _db.Clients.ToListAsync(ct),
            products = await _db.Products.ToListAsync(ct),
            invoices = await _db.Invoices.Include(i => i.Items).ToListAsync(ct),
            purchases = await _db.Purchases.Include(p => p.Items).ToListAsync(ct),
            expenses = await _db.Expenses.ToListAsync(ct),
            receipts = await _db.Receipts.ToListAsync(ct),
            orders = await _db.SalesOrders.Include(o => o.Items).ToListAsync(ct),
            returnOrders = await _db.ReturnOrders.Include(r => r.Items).ToListAsync(ct),
            deliveries = await _db.Deliveries.ToListAsync(ct),
            employees = await _db.Employees.ToListAsync(ct)
        };
        return Ok(data);
    }

}