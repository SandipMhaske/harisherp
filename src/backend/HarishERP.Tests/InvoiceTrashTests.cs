using HarishERP.Api.Controllers;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using HarishERP.Infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HarishERP.Tests;

public class InvoiceTrashTests
{
    [Fact]
    public async Task Delete_TrashesInvoiceAndReversesStock()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 100m };
        var invoice = NewInvoice("INV-TRASH-1", product, 3m);
        db.Products.Add(product);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var response = await new InvoicesController(db, null!, null!).Delete(invoice.Id);

        Assert.IsType<NoContentResult>(response);
        Assert.Equal(103m, (await db.Products.SingleAsync()).Stock);
        Assert.Contains(await db.StockMoves.ToListAsync(), m => m.Delta == 3m && m.Reason == "trash");
        Assert.Equal(0, await db.Invoices.CountAsync());
        Assert.True((await db.Invoices.IgnoreQueryFilters().SingleAsync()).IsTrashed);
    }

    [Fact]
    public async Task Restore_ReappliesStockAndClearsTrashFlag()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 100m };
        var invoice = NewInvoice("INV-TRASH-2", product, 3m);
        invoice.IsTrashed = true;
        invoice.TrashedAtUtc = DateTime.UtcNow;
        db.Products.Add(product);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var response = await new TrashController(db, new FixedTenantContext()).Restore(invoice.Id.ToString(), default);

        Assert.IsType<OkObjectResult>(response);
        Assert.Equal(97m, (await db.Products.SingleAsync()).Stock);
        Assert.Contains(await db.StockMoves.ToListAsync(), m => m.Delta == -3m && m.Reason == "trash-restore");
        Assert.Equal(1, await db.Invoices.CountAsync());
        Assert.False((await db.Invoices.SingleAsync()).IsTrashed);
    }

    [Fact]
    public async Task Purge_RemovesTrashedInvoiceWithoutSecondStockMove()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 100m };
        var invoice = NewInvoice("INV-TRASH-3", product, 3m);
        invoice.IsTrashed = true;
        db.Products.Add(product);
        db.Invoices.Add(invoice);
        await db.SaveChangesAsync();

        var response = await new TrashController(db, new FixedTenantContext()).Purge("INV-TRASH-3", default);

        Assert.IsType<NoContentResult>(response);
        Assert.Equal(100m, (await db.Products.SingleAsync()).Stock);
        Assert.Empty(await db.StockMoves.ToListAsync());
        Assert.Equal(0, await db.Invoices.IgnoreQueryFilters().CountAsync());
    }

    [Fact]
    public async Task Purge_KeepsJournalOfActiveInvoiceWithSameNumber()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 100m };
        var trashed = NewInvoice("INV-DUP", product, 1m);
        trashed.IsTrashed = true;
        var active = NewInvoice("INV-DUP", product, 1m);
        db.Products.Add(product);
        db.Invoices.AddRange(trashed, active);
        db.JournalEntries.Add(new JournalEntry
        {
            Date = DateTime.UtcNow.Date, Ref = "bill-INV-DUP", RefType = "invoice",
            Lines = { new JournalLine { Account = "1130", Debit = 10m }, new JournalLine { Account = "4110", Credit = 10m } }
        });
        await db.SaveChangesAsync();

        var response = await new TrashController(db, new FixedTenantContext()).Purge(trashed.Id.ToString(), default);

        Assert.IsType<NoContentResult>(response);
        Assert.NotNull(await db.JournalEntries.SingleOrDefaultAsync(j => j.Ref == "bill-INV-DUP"));
        Assert.NotNull(await db.Invoices.SingleOrDefaultAsync(i => i.Id == active.Id));
    }

    [Fact]
    public async Task Delete_BlocksCreditSource_UnlessForced()
    {
        await using var db = NewDb();
        var product = new Product { Name = "Widget", Stock = 100m };
        var source = NewInvoice("INV-CREDIT-SOURCE", product, 1m);
        db.Products.Add(product);
        db.Invoices.Add(source);
        await db.SaveChangesAsync();

        var dependent = NewInvoice("INV-CREDIT-TARGET", product, 1m);
        dependent.Payments.Add(new InvoicePayment
        {
            CreditSourceBillIds = $"[\"{source.Id}\"]",
            PaymentMode = "credit-applied",
            Amount = 10m
        });
        db.Invoices.Add(dependent);
        await db.SaveChangesAsync();

        var controller = new InvoicesController(db, null!, null!);
        var blocked = await controller.Delete(source.Id);
        Assert.IsType<ConflictObjectResult>(blocked);
        Assert.Equal(100m, (await db.Products.SingleAsync()).Stock);

        var forced = await controller.Delete(source.Id, force: "1");
        Assert.IsType<NoContentResult>(forced);
        Assert.True((await db.Invoices.IgnoreQueryFilters().SingleAsync(i => i.Id == source.Id)).IsTrashed);
    }

    private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"invoice-trash-{Guid.NewGuid():N}").Options);

    private static Invoice NewInvoice(string number, Product product, decimal qty) => new()
    {
        InvoiceNumber = number,
        InvoiceType = "tax-invoice",
        InvoiceDate = DateTime.UtcNow.Date,
        Items = { new InvoiceItem { ProductId = product.Id, Quantity = qty, Rate = 10m } }
    };

    private sealed class FixedTenantContext : ITenantContext
    {
        public string? TenantKey => null;
        public string? BranchId => null;
    }
}
