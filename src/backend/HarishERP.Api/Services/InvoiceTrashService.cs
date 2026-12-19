using System.Text.Json;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

public static class InvoiceTrashService
{
    private sealed record BatchAlloc(Guid BatchId, decimal Qty);

    public static async Task ApplyStockAsync(AppDbContext db, Invoice inv, bool restoring, CancellationToken ct)
    {
        var ids = inv.Items.Where(i => i.ProductId.HasValue && i.Quantity != 0)
            .Select(i => i.ProductId!.Value).Distinct().ToList();
        if (ids.Count == 0) return;

        var products = await db.Products.Where(p => ids.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var originalSign = inv.InvoiceType == "credit-note" ? 1m : -1m;
        var sign = restoring ? originalSign : -originalSign;

        foreach (var item in inv.Items.Where(i => i.ProductId.HasValue && i.Quantity != 0))
        {
            if (!products.TryGetValue(item.ProductId!.Value, out var product)) continue;
            var delta = sign * item.Quantity;
            var unitCost = Math.Max(0, product.AverageCost);
            var totalCost = Math.Round(Math.Abs(item.Quantity) * unitCost, 4);
            if (delta < 0)
            {
                var consumed = await InventoryCosting.ConsumeAsync(db, product, item.Quantity, ct);
                unitCost = consumed.UnitCost;
                totalCost = consumed.TotalCost;
            }
            else
            {
                InventoryCosting.ReturnLayer(db, product, item.Quantity, unitCost, "trash", inv.InvoiceNumber);
            }
            product.Stock += delta;
            db.StockMoves.Add(new StockMove
            {
                ProductId = product.Id,
                Type = "adjustment",
                Delta = delta,
                Qty = Math.Abs(item.Quantity),
                Reason = restoring ? "trash-restore" : "trash",
                Note = inv.InvoiceNumber,
                Date = DateTime.UtcNow.Date,
                UnitCost = unitCost,
                TotalCost = totalCost
            });
        }

        // Reverse batch allocations recorded on lines (sale consumed; CN restored original batch).
        var allocs = inv.Items.SelectMany(ParseAllocs).ToList();
        if (allocs.Count > 0)
        {
            var batchIds = allocs.Select(a => a.BatchId).Distinct().ToList();
            var batches = await db.ProductBatches.Where(b => batchIds.Contains(b.Id)).ToDictionaryAsync(b => b.Id, ct);
            var batchOriginal = inv.InvoiceType == "credit-note" ? 1m : -1m;
            foreach (var a in allocs)
            {
                if (!batches.TryGetValue(a.BatchId, out var batch)) continue;
                batch.AvailableQty = Math.Round(batch.AvailableQty + (restoring ? batchOriginal : -batchOriginal) * a.Qty, 3);
            }
        }

        // Reverse serial assignments (best-effort by serial+product).
        var serials = inv.Items.Where(i => i.ProductId.HasValue && !string.IsNullOrWhiteSpace(i.SerialNumbersJson))
            .SelectMany(i => (i.SerialNumbersJson ?? "").Split(new[] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(sn => new { ProductId = i.ProductId!.Value, Serial = sn }))
            .ToList();
        if (serials.Count == 0) return;
        var sns = serials.Select(x => x.Serial).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var rows = await db.ProductSerials.Where(s => sns.Contains(s.SerialNumber)).ToListAsync(ct);
        foreach (var x in serials)
        {
            var row = rows.FirstOrDefault(s => string.Equals(s.SerialNumber, x.Serial, StringComparison.OrdinalIgnoreCase) && s.ProductId == x.ProductId);
            if (row is null) continue;
            if (inv.InvoiceType == "credit-note")
            {
                row.Status = restoring ? "returned" : "sold";
                row.SoldAtUtc = restoring ? null : DateTime.UtcNow;
                row.InvoiceId = restoring ? inv.Id : row.InvoiceId;
            }
            else
            {
                row.Status = restoring ? "sold" : "available";
                row.SoldAtUtc = restoring ? DateTime.UtcNow : null;
                row.InvoiceId = restoring ? inv.Id : null;
            }
        }
    }

    private static IEnumerable<BatchAlloc> ParseAllocs(InvoiceItem item)
    {
        if (string.IsNullOrWhiteSpace(item.BatchAllocationsJson)) return [];
        try
        {
            using var doc = JsonDocument.Parse(item.BatchAllocationsJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return [];
            var list = new List<BatchAlloc>();
            foreach (var el in doc.RootElement.EnumerateArray())
            {
                if (el.TryGetProperty("batchId", out var idEl) && Guid.TryParse(idEl.GetString(), out var id)
                    && el.TryGetProperty("qty", out var qtyEl) && qtyEl.TryGetDecimal(out var qty) && qty > 0)
                    list.Add(new BatchAlloc(id, qty));
            }
            return list;
        }
        catch { return []; }
    }
}
