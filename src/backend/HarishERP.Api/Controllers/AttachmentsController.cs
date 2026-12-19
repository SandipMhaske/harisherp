using HarishERP.Application.DTOs;
using HarishERP.Domain.Entities;
using HarishERP.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HarishERP.Api.Controllers;

/// <summary>
/// One file per invoice or expense (bill photo, signed POD, vendor bill PDF).
/// Bytes go to disk; the row is the tenant-filtered index. Files are only served
/// through this authenticated endpoint, never as static files.
/// </summary>
[ApiController]
[Route("api/attachments")]
[Authorize(Roles = "Owner,Admin,Accountant,Staff,Approver")]
public sealed class AttachmentsController : ControllerBase
{
    // Allowlist by declared type; the extension is chosen here, never taken from the upload.
    private static readonly Dictionary<string, string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["application/pdf"] = ".pdf"
    };

    private static readonly string[] OwnerTypes = ["invoice", "expense", "delivery", "signature"];

    private readonly AppDbContext _db;
    private readonly AttachmentOptions _options;
    private readonly IWebHostEnvironment _env;

    public AttachmentsController(AppDbContext db, IOptions<AttachmentOptions> options, IWebHostEnvironment env)
    {
        _db = db;
        _options = options.Value;
        _env = env;
    }

    private string Root
    {
        get
        {
            var root = string.IsNullOrWhiteSpace(_options.Root) ? "uploads" : _options.Root;
            return Path.IsPathRooted(root) ? root : Path.Combine(_env.ContentRootPath, root);
        }
    }

    [HttpGet]
    public async Task<ActionResult<AttachmentDto>> Get([FromQuery] string ownerType, [FromQuery] Guid ownerId, CancellationToken ct)
    {
        if (!OwnerTypes.Contains(ownerType)) return BadRequest(new { error = "ownerType must be invoice, expense, delivery or signature" });
        var attachment = await _db.Attachments.AsNoTracking()
            .FirstOrDefaultAsync(a => a.OwnerType == ownerType && a.OwnerId == ownerId, ct);
        return attachment is null ? NoContent() : Ok(ToDto(attachment));
    }

    [HttpPost]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<ActionResult<AttachmentDto>> Upload(
        [FromQuery] string ownerType, [FromQuery] Guid ownerId, IFormFile? file, CancellationToken ct)
    {
        if (!OwnerTypes.Contains(ownerType)) return BadRequest(new { error = "ownerType must be invoice, expense, delivery or signature" });
        if (file is null || file.Length == 0) return BadRequest(new { error = "A file is required" });
        if (file.Length > _options.MaxBytes)
            return BadRequest(new { error = $"File must be {_options.MaxBytes / (1024 * 1024)} MB or smaller" });

        var exists = ownerType switch
        {
            "invoice" => await _db.Invoices.AnyAsync(i => i.Id == ownerId, ct),
            "expense" => await _db.Expenses.AnyAsync(e => e.Id == ownerId, ct),
            _ => await _db.Deliveries.AnyAsync(d => d.Id == ownerId, ct)
        };
        if (!exists) return NotFound();

        var declared = file.ContentType.Split(';')[0].Trim();
        if (!Allowed.TryGetValue(declared, out var extension))
            return BadRequest(new { error = "Only JPEG, PNG, WebP images and PDF files are allowed" });

        // Buffer once so the magic-byte check and the write see the same bytes.
        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var bytes = buffer.ToArray();
        if (!LooksLike(bytes, declared)) return BadRequest(new { error = "File content does not match its type" });

        var storedName = Guid.NewGuid().ToString("N") + extension;
        var folder = Path.Combine(Root, ownerType, ownerId.ToString("N"));
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, storedName);
        await System.IO.File.WriteAllBytesAsync(path, bytes, ct);

        var existing = await _db.Attachments
            .FirstOrDefaultAsync(a => a.OwnerType == ownerType && a.OwnerId == ownerId, ct);
        var previousName = existing?.StoredName;
        if (existing is null)
        {
            existing = new Attachment { OwnerType = ownerType, OwnerId = ownerId };
            _db.Attachments.Add(existing);
        }
        existing.FileName = DisplayName(file.FileName);
        existing.ContentType = declared;
        existing.SizeBytes = bytes.Length;
        existing.StoredName = storedName;
        existing.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        if (previousName is not null && previousName != storedName)
            TryDelete(Path.Combine(folder, previousName));

        return Ok(ToDto(existing));
    }

    [HttpGet("{id:guid}/file")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var attachment = await _db.Attachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct);
        if (attachment is null) return NotFound();
        var path = Path.Combine(Root, attachment.OwnerType, attachment.OwnerId.ToString("N"), attachment.StoredName);
        if (!System.IO.File.Exists(path)) return NotFound();
        // Download rather than inline: no script-capable type is ever rendered by this origin.
        return PhysicalFile(path, attachment.ContentType, attachment.FileName);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var attachment = await _db.Attachments.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (attachment is null) return NotFound();
        _db.Attachments.Remove(attachment);
        await _db.SaveChangesAsync(ct);
        TryDelete(Path.Combine(Root, attachment.OwnerType, attachment.OwnerId.ToString("N"), attachment.StoredName));
        return NoContent();
    }

    private void TryDelete(string path)
    {
        // A leftover file is unreachable once its row is gone; log nothing that leaks the path.
        try { if (System.IO.File.Exists(path)) System.IO.File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static string DisplayName(string name)
    {
        var trimmed = Path.GetFileName(name).Trim();
        var clean = new string(trimmed.Where(c => !char.IsControl(c)).ToArray());
        if (clean.Length == 0) clean = "attachment";
        return clean.Length > 260 ? clean[..260] : clean;
    }

    /// <summary>Header check only: PDF, JPEG, PNG and WebP all start with a fixed signature.</summary>
    private static bool LooksLike(byte[] bytes, string contentType) => contentType switch
    {
        "application/pdf" => bytes.Length > 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46,
        "image/jpeg" => bytes.Length > 2 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        "image/png" => bytes.Length > 7 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47,
        "image/webp" => bytes.Length > 11 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F'
                        && bytes[8] == 'W' && bytes[9] == 'E' && bytes[10] == 'B' && bytes[11] == 'P',
        _ => false
    };

    private static AttachmentDto ToDto(Attachment a) =>
        new(a.Id, a.OwnerType, a.OwnerId, a.FileName, a.ContentType, a.SizeBytes, a.CreatedAtUtc);
}
