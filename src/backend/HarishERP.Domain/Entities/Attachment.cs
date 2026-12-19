using HarishERP.Domain.Common;

namespace HarishERP.Domain.Entities;

/// <summary>One stored file per invoice or expense; the bytes live on disk, this row is the index.</summary>
public sealed class Attachment : BaseEntity
{
    public string OwnerType { get; set; } = string.Empty; // invoice | expense
    public Guid OwnerId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string ContentType { get; set; } = string.Empty;
    public long SizeBytes { get; set; }
    /// <summary>Server-generated name inside the owner folder; never the client's file name.</summary>
    public string StoredName { get; set; } = string.Empty;
}
