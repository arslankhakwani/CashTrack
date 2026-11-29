namespace CashTrack.Services;

/// <summary>
/// SMTP email and support contact settings bound from configuration / User Secrets.
/// Never hardcode credentials in appsettings.json; set Username and Password via dotnet user-secrets or environment variables.
/// </summary>
public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public bool EnableSsl { get; set; } = true;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromEmail { get; set; } = string.Empty;
    public string FromName { get; set; } = "CashTrack";
    public string SupportEmail { get; set; } = "support@cashtrack.app";

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        !string.IsNullOrWhiteSpace(Username) &&
        !string.IsNullOrWhiteSpace(Password);
}

