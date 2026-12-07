using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using PrintLib.Application.Auth;

namespace PrintLib.Infrastructure.Email;

/// <summary>
/// Delivers e-mails in the background, so that response times do not reveal whether an account exists.
/// </summary>
internal sealed partial class EmailQueue(IOptions<SmtpOptions> options, ILogger<EmailQueue> logger)
    : BackgroundService, IEmailSender
{
    private readonly Channel<EmailMessage> _queue = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(100) { FullMode = BoundedChannelFullMode.DropWrite });

    public ValueTask SendAsync(EmailMessage message, CancellationToken cancellationToken) =>
        _queue.Writer.WriteAsync(message, cancellationToken);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await DeliverAsync(message, stoppingToken);
            }
#pragma warning disable CA1031 // One failed delivery must not stop the service.
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
#pragma warning restore CA1031
            {
                LogFailed(logger, exception);
            }
        }
    }

    private async Task DeliverAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        var smtp = options.Value;
        if (string.IsNullOrWhiteSpace(smtp.Host))
        {
            LogStub(logger, message.To, message.Subject, message.Body);
            return;
        }

        using var mail = new MimeMessage();
        mail.From.Add(MailboxAddress.Parse(smtp.From));
        mail.To.Add(MailboxAddress.Parse(message.To));
        mail.Subject = message.Subject;
        mail.Body = new TextPart("plain") { Text = message.Body };

        using var client = new SmtpClient();

        // Port 465 is TLS from the start; otherwise STARTTLS is mandatory as soon as credentials are used.
        var security = smtp.Port == 465 ? SecureSocketOptions.SslOnConnect
            : string.IsNullOrEmpty(smtp.User) ? SecureSocketOptions.StartTlsWhenAvailable
            : SecureSocketOptions.StartTls;
        await client.ConnectAsync(smtp.Host, smtp.Port, security, cancellationToken);
        if (!string.IsNullOrEmpty(smtp.User))
        {
            await client.AuthenticateAsync(smtp.User, smtp.Password, cancellationToken);
        }

        await client.SendAsync(new SendRequest(mail), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
    }

    [LoggerMessage(LogLevel.Warning, "SMTP is not configured. E-mail to {To}, subject {Subject}:\n{Body}")]
    private static partial void LogStub(ILogger logger, string to, string subject, string body);

    [LoggerMessage(LogLevel.Error, "Sending an e-mail failed.")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
