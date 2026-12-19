using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class RecurringInvoice : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public string Frequency { get; set; } = "monthly"; // daily|weekly|monthly|quarterly|yearly
    public int Interval { get; set; } = 1;
    public DateTime? NextDate { get; set; }
    public DateTime? LastGenerated { get; set; }
    public string EndMode { get; set; } = "none"; // none|maxOccurrences|endDate
    public DateTime? EndDate { get; set; }
    public int MaxOccurrences { get; set; }
    public int Occurrences { get; set; }
    public string InvoiceSnapshotJson { get; set; } = "{}";
}