namespace PrintLib.Infrastructure.Email;

/// <summary>Environment variables SMTP_*. Without a host, messages are only logged.</summary>
public sealed class SmtpOptions
{
    public string Host { get; set; } = string.Empty;

    public int Port { get; set; } = 587;

    public string User { get; set; } = string.Empty;

    public string Password { get; set; } = string.Empty;

    public string From { get; set; } = string.Empty;
}
