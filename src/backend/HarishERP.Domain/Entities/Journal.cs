using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class JournalEntry : BaseEntity
{
    public string LegacyId { get; set; } = string.Empty;
    public DateTime Date { get; set; }
    public string Ref { get; set; } = string.Empty;
    public string RefType { get; set; } = string.Empty;
    public string Narration { get; set; } = string.Empty;
    public decimal TotalDebit { get; set; }
    public decimal TotalCredit { get; set; }
    public List<JournalLine> Lines { get; set; } = new();
}

public sealed class JournalLine : BaseEntity
{
    public Guid JournalEntryId { get; set; }
    public JournalEntry? JournalEntry { get; set; }
    public string Account { get; set; } = string.Empty;
    public decimal Debit { get; set; }
    public decimal Credit { get; set; }
}
