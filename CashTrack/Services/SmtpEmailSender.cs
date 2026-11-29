using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace CashTrack.Services;

/// <summary>
/// Sends branded HTML emails over SMTP for account creation, updates, and password resets.
/// Falls back to structured logging if SMTP credentials have not been configured yet.
/// </summary>
public class SmtpEmailSender : IEmailSender
{
    private readonly SmtpSettings _settings;
    private readonly ILogger<SmtpEmailSender> _logger;

    public SmtpEmailSender(IOptions<SmtpSettings> options, ILogger<SmtpEmailSender> logger)
    {
        _settings = options.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var wrappedHtml = WrapInBrandTemplate(subject, htmlMessage, _settings.SupportEmail);

        if (!_settings.IsConfigured)
        {
            _logger.LogWarning(
                "SMTP is not configured yet. Email to {Recipient} with subject '{Subject}' was not sent. Configure Smtp:Host, Smtp:Username, and Smtp:Password using dotnet user-secrets.\nContent: {Body}",
                email,
                subject,
                htmlMessage);
            return;
        }

        var fromAddress = string.IsNullOrWhiteSpace(_settings.FromEmail)
            ? _settings.Username
            : _settings.FromEmail;

        using var message = new MailMessage
        {
            From = new MailAddress(fromAddress, _settings.FromName),
            Subject = subject,
            Body = wrappedHtml,
            IsBodyHtml = true
        };
        message.To.Add(new MailAddress(email));

        using var client = new SmtpClient(_settings.Host, _settings.Port)
        {
            EnableSsl = _settings.EnableSsl,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(_settings.Username, _settings.Password),
            DeliveryMethod = SmtpDeliveryMethod.Network,
            Timeout = 15000
        };

        try
        {
            await client.SendMailAsync(message);
            _logger.LogInformation("SMTP email sent to {Recipient} with subject '{Subject}'.", email, subject);
        }
        catch (Exception ex)
        {
            // Log clearly without leaking SMTP credentials or crashing the user flow
            _logger.LogError(ex, "Failed to send SMTP email to {Recipient} with subject '{Subject}'.", email, subject);
        }
    }

    private static string WrapInBrandTemplate(string subject, string innerHtml, string supportEmail)
    {
        var safeSupport = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(supportEmail) ? "support@cashtrack.app" : supportEmail);
        var safeTitle = WebUtility.HtmlEncode(subject);

        return $@"<!DOCTYPE html>
<html lang=""en"">
<head>
  <meta charset=""utf-8"" />
  <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
  <title>{safeTitle}</title>
</head>
<body style=""margin:0;padding:24px;background-color:#F4F6F9;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;color:#111827;"">
  <table role=""presentation"" width=""100%"" cellspacing=""0"" cellpadding=""0"" style=""max-width:560px;margin:0 auto;background:#FFFFFF;border-radius:16px;overflow:hidden;border:1px solid #E5E7EB;"">
    <tr>
      <td style=""background:#0F9D8A;padding:20px 24px;color:#FFFFFF;font-size:20px;font-weight:700;"">
        CashTrack
      </td>
    </tr>
    <tr>
      <td style=""padding:24px;font-size:15px;line-height:1.6;color:#111827;"">
        {innerHtml}
      </td>
    </tr>
    <tr>
      <td style=""padding:16px 24px;background:#F8FAFC;border-top:1px solid #E5E7EB;font-size:12px;color:#6B7280;"">
        Need help or want to update your email address? Contact us at
        <a href=""mailto:{safeSupport}"" style=""color:#0F9D8A;text-decoration:none;font-weight:600;"">{safeSupport}</a>.
      </td>
    </tr>
  </table>
</body>
</html>";
    }
}

