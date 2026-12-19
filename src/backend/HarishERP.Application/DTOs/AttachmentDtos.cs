namespace HarishERP.Application.DTOs;

public record AttachmentDto(
    Guid Id,
    string OwnerType,
    Guid OwnerId,
    string FileName,
    string ContentType,
    long SizeBytes,
    DateTime UploadedAtUtc);

public sealed class AttachmentOptions
{
    /// <summary>Absolute folder for uploaded files. Defaults to <c>{ContentRoot}/uploads</c>.</summary>
    public string Root { get; set; } = string.Empty;
    public int MaxBytes { get; set; } = 5 * 1024 * 1024;
}
