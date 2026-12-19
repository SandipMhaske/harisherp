using FluentAssertions;
using HarishERP.Api.Services;
using HarishERP.Domain.Entities;

namespace HarishERP.Tests;

public class JournalPostingUtilitiesTests
{
    [Fact]
    public void InvoicePayment_debits_bank_for_upi_and_credits_receivable()
    {
        var e = JournalPosting.BuildInvoicePayment(Guid.NewGuid(), "INV/1", "Client", 1180.50m, "upi", new DateTime(2026, 12, 3));
        e.RefType.Should().Be("receipt");
        e.Lines.Should().Contain(l => l.Account == "1120" && l.Debit == 1180.50m);
        e.Lines.Should().Contain(l => l.Account == "1130" && l.Credit == 1180.50m);
        e.TotalDebit.Should().Be(e.TotalCredit);
    }

    [Fact]
    public void InvoicePayment_uses_cash_for_unlisted_mode()
    {
        var e = JournalPosting.BuildInvoicePayment(Guid.NewGuid(), "INV/1", "Client", 100m, "cash", DateTime.UtcNow);
        e.Lines.Should().Contain(l => l.Account == "1110" && l.Debit == 100m);
    }

    [Fact]
    public void Reversal_mirrors_lines_and_keeps_ref()
    {
        var original = JournalPosting.BuildInvoicePayment(Guid.NewGuid(), "INV/1", "Client", 100m, "cash", new DateTime(2026, 12, 1));
        var reversal = JournalPosting.BuildReversal(original, new DateTime(2026, 12, 2), "wrong entry");
        reversal.Ref.Should().Be(original.Ref);
        reversal.RefType.Should().Be("reversal");
        reversal.Narration.Should().Be("wrong entry");
        reversal.Lines.Should().Contain(l => l.Account == "1110" && l.Credit == 100m);
        reversal.Lines.Should().Contain(l => l.Account == "1130" && l.Debit == 100m);
    }

    [Fact]
    public void OpeningBalance_keeps_compound_lines_and_ref()
    {
        var lines = new[]
        {
            new JournalLine { Account = "1110", Debit = 500m },
            new JournalLine { Account = "1130", Debit = 1500m },
            new JournalLine { Account = "3100", Credit = 2000m }
        };
        var e = JournalPosting.BuildOpeningBalance(lines, new DateTime(2026, 4, 1));
        e.Ref.Should().Be("opening_2026-04-01");
        e.RefType.Should().Be("opening");
        e.Lines.Should().HaveCount(3);
        e.TotalDebit.Should().Be(2000m);
        e.TotalCredit.Should().Be(2000m);
    }
}
