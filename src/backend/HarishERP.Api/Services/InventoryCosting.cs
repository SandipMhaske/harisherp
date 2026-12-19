using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Api.Services;

public static class InventoryCosting
{
    public sealed record CostResult(decimal Qty, decimal TotalCost, decimal UnitCost);

    // Weighted-average book value used for products that are not on FIFO.
    public static void ApplyPurchase(Product product, decimal qty, decimal unitCost)
    {
        if (qty <= 0) return;
        var old = Math.Max(0, product.Stock);
        var oldValue = old * Math.Max(0, product.AverageCost);
        var newValue = oldValue + (qty * Math.Max(0, unitCost));
        var newQty = old + qty;
        product.AverageCost = newQty > 0 ? Math.Round(newValue / newQty, 4) : product.AverageCost;
        product.Stock = Math.Round(newQty, 3);
        if (product.PurchasePrice <= 0) product.PurchasePrice = Math.Round(Math.Max(0, unitCost), 4);
    }

    /// <summary>Record a received layer. Caller is responsible for the product stock/weighted-average update.</summary>
    public static InventoryCostLayer AddLayer(AppDbContext db, Product product, decimal qty, decimal unitCost,
        string sourceType, string sourceRef, DateTime? receivedOn = null)
    {
        var layer = new InventoryCostLayer
        {
            ProductId = product.Id,
            SourceType = sourceType,
            SourceRef = sourceRef,
            QtyReceived = Math.Round(Math.Max(0, qty), 3),
            QtyRemaining = Math.Round(Math.Max(0, qty), 3),
            UnitCost = Math.Round(Math.Max(0, unitCost), 4),
            ReceivedOn = (receivedOn ?? DateTime.UtcNow).Date
        };
        db.InventoryCostLayers.Add(layer);
        return layer;
    }

    /// <summary>
    /// Consume stock FIFO. Products on FIFO are valued from layers; other products keep the
    /// weighted-average rate for COGS while layers only track remaining quantities.
    /// Missing layers fall back to the product average cost (never silently free).
    /// </summary>
    public static async Task<CostResult> ConsumeAsync(AppDbContext db, Product product, decimal qty,
        CancellationToken ct = default)
    {
        if (qty <= 0) return new CostResult(0, 0, 0);

        var layers = await db.InventoryCostLayers
            .Where(l => l.ProductId == product.Id && l.QtyRemaining > 0)
            .OrderBy(l => l.ReceivedOn).ThenBy(l => l.CreatedAtUtc)
            .ToListAsync(ct);

        var remaining = qty;
        var layerCost = 0m;
        foreach (var layer in layers)
        {
            if (remaining <= 0) break;
            var take = Math.Min(layer.QtyRemaining, remaining);
            layer.QtyRemaining -= take;
            remaining -= take;
            layerCost += take * layer.UnitCost;
        }
        if (remaining > 0) layerCost += remaining * Math.Max(0, product.AverageCost);

        var fifo = string.Equals(product.ValuationMethod, "fifo", StringComparison.OrdinalIgnoreCase);
        if (fifo)
        {
            var leftQty = layers.Sum(l => l.QtyRemaining);
            var leftValue = layers.Sum(l => l.QtyRemaining * l.UnitCost);
            product.AverageCost = leftQty > 0 ? Math.Round(leftValue / leftQty, 4) : 0;
        }
        else
        {
            layerCost = qty * Math.Max(0, product.AverageCost);
        }

        return new CostResult(qty, Math.Round(layerCost, 4), Math.Round(layerCost / qty, 4));
    }

    /// <summary>Return sold/received stock to a layer (credit notes, voided issues, manufacturing returns).</summary>
    public static void ReturnLayer(AppDbContext db, Product product, decimal qty, decimal? unitCost,
        string sourceType, string sourceRef, DateTime? date = null)
    {
        if (qty <= 0) return;
        AddLayer(db, product, qty, unitCost ?? Math.Max(0, product.AverageCost), sourceType, sourceRef, date);
    }
}
