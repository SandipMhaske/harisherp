namespace HarishERP.Application.Abstractions;

/// <summary>
/// Publishes to an ntfy topic (https://ntfy.sh or self-hosted). Best effort:
/// failures are logged and never fail the caller. No work until Topic is set.
/// </summary>
public sealed class NtfyOptions
{
    public string Server { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public string BaseUrl { get; set; } = string.Empty;
}

public interface INtfySender
{
    bool IsConfigured { get; }
    Task PublishAsync(string title, string body, string tag, string? url = null, CancellationToken ct = default);
}
