using System.Net;
using System.Net.Mail;
using HarishERP.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace HarishERP.Infrastructure.Notifications;

/// <summary>Config-gated SMTP sender. Empty Email:Host means every caller sees IsConfigured == false.</summary>
public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    private readonly EmailOptions _options = options.Value;

    public bool IsConfigured => _options.IsConfigured;

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct = default)
    {
        if (!_options.IsConfigured) throw new InvalidOperationException("Email:Host and Email:From are required");
        if (!MailAddress.TryCreate(to, out var recipient)) throw new ArgumentException("A valid recipient address is required", nameof(to));

        using var message = new MailMessage(new MailAddress(_options.From), recipient)
        {
            Subject = subject,
            Body = body,
            // ₹ and the em dash are not ASCII; without this the text arrives as '?'.
            BodyEncoding = System.Text.Encoding.UTF8,
            SubjectEncoding = System.Text.Encoding.UTF8
        };
        using var client = new SmtpClient(_options.Host, _options.Port)
        {
            EnableSsl = _options.UseSsl,
            Timeout = 15_000
        };
        if (!string.IsNullOrWhiteSpace(_options.User))
            client.Credentials = new NetworkCredential(_options.User, _options.Password);
        await client.SendMailAsync(message, ct);
    }
}
