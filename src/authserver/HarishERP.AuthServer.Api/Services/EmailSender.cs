using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SendGrid;
using SendGrid.Helpers.Mail;

namespace HarishERP.AuthServer.Services;

public interface IEmailSender
{
    Task<Response> SendEmailAsync(string email, string subject, string message);
}

public class EmailSender : IEmailSender
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(IConfiguration config, ILogger<EmailSender> logger)
    {
        _config = config;
        _logger = logger;
    }

    public async Task<Response> SendEmailAsync(string email, string subject, string message)
    {
        var sendGridKey = _config["Email:SendGridKey"];
        var fromEmail = _config["Email:SendGridEmailAddress"];
        if (string.IsNullOrWhiteSpace(fromEmail)) fromEmail = _config["Email:FromEmail"];
        var fromName = _config["Email:FromName"];

        if (string.IsNullOrWhiteSpace(sendGridKey))
        {
            // Fallback: try SMTP if configured
            var smtpHost = _config["Email:SmtpHost"];
            if (string.IsNullOrWhiteSpace(smtpHost))
            {
                _logger.LogWarning("Email not configured (no SendGrid key or SMTP host). Would send to {Email}: {Subject}", email, subject);
                _logger.LogInformation("Email body preview: {Message}", message.Length > 200 ? message[..200] + "..." : message);
                return new Response(System.Net.HttpStatusCode.OK, null, null);
            }
            if (string.IsNullOrWhiteSpace(fromEmail) || string.IsNullOrWhiteSpace(fromName))
                throw new InvalidOperationException("Email:FromEmail (or Email:SendGridEmailAddress) and Email:FromName must be configured.");
            return await SendViaSmtpAsync(email, subject, message, smtpHost, fromEmail, fromName);
        }
        if (string.IsNullOrWhiteSpace(fromEmail) || string.IsNullOrWhiteSpace(fromName))
            throw new InvalidOperationException("Email:FromEmail (or Email:SendGridEmailAddress) and Email:FromName must be configured.");

        try
        {
            var client = new SendGridClient(sendGridKey);
            var from = new EmailAddress(fromEmail, fromName);
            var to = new EmailAddress(email);
            var msg = MailHelper.CreateSingleEmail(from, to, subject, message, message);

            var response = await client.SendEmailAsync(msg);
            _logger.LogInformation("Email sent to {Email}: {Subject} - Status: {StatusCode}", email, subject, response.StatusCode);
            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email to {Email}: {Subject}", email, subject);
            return new Response(System.Net.HttpStatusCode.InternalServerError, null, null);
        }
    }

    private async Task<Response> SendViaSmtpAsync(string email, string subject, string message, string smtpHost, string fromEmail, string fromName)
    {
        try
        {
            var smtpPort = int.TryParse(_config["Email:SmtpPort"], out var port) ? port : 587;
            var smtpUser = _config["Email:SmtpUser"];
            var smtpPass = _config["Email:SmtpPassword"];

            using var client = new System.Net.Mail.SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = true,
                Credentials = new System.Net.NetworkCredential(smtpUser, smtpPass),
                Timeout = 30000
            };

            var mailMessage = new System.Net.Mail.MailMessage
            {
                From = new System.Net.Mail.MailAddress(fromEmail, fromName),
                Subject = subject,
                Body = message,
                IsBodyHtml = true
            };
            mailMessage.To.Add(email);

            await client.SendMailAsync(mailMessage);
            _logger.LogInformation("Email sent via SMTP to {Email}: {Subject}", email, subject);
            return new Response(System.Net.HttpStatusCode.OK, null, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMTP email to {Email}: {Subject}", email, subject);
            return new Response(System.Net.HttpStatusCode.InternalServerError, null, null);
        }
    }
}