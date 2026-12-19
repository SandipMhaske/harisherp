using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

public sealed class CrmLead : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Company { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Status { get; set; } = "new"; // new|qualified|proposal|won|lost
    public string Source { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
}

public sealed class CrmOpportunity : BaseEntity
{
    public Guid? LeadId { get; set; }
    public Guid? ClientId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Stage { get; set; } = "prospect"; // prospect|proposal|negotiation|won|lost
    public DateTime? CloseDate { get; set; }
}

public sealed class Project : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public Guid? ClientId { get; set; }
    public string Status { get; set; } = "active"; // active|on-hold|completed|cancelled
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
}

public sealed class ProjectTask : BaseEntity
{
    public Guid ProjectId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Status { get; set; } = "todo"; // todo|doing|done
    public string? Assignee { get; set; }
    public DateTime? DueDate { get; set; }
}

public sealed class TimesheetEntry : BaseEntity
{
    public Guid? ProjectId { get; set; }
    public Guid? TaskId { get; set; }
    public Guid? EmployeeId { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow.Date;
    public decimal Hours { get; set; }
    public string Notes { get; set; } = string.Empty;
}
