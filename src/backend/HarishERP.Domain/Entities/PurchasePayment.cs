namespace HarishERP.Domain.Entities;

// Child record, like PurchaseItem: no rowversion or change-sink noise.
public sealed class PurchasePayment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PurchaseId { get; set; }
    public decimal Amount { get; set; }
    public string Mode { get; set; } = "bank transfer";
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public Purchase Purchase { get; set; } = null!;
}
