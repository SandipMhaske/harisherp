using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class Client : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string Pin { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Country { get; set; } = "India";
    public string Gstin { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public bool IsSEZ { get; set; }
    public string PreferredPaperSize { get; set; } = "a4";
    public string PreferredCurrency { get; set; } = "INR";
    public bool AutoPrint { get; set; }
    public string Route { get; set; } = string.Empty;
    /// <summary>Legacy `CLIENT_GROUPS` (Retailer/Wholesaler/...). Free text so legacy values import unchanged.</summary>
    public string Group { get; set; } = "Other";
    public string LutNumber { get; set; } = string.Empty;
    public DateTime? LutValidUpto { get; set; }
    public decimal? CreditLimit { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
}