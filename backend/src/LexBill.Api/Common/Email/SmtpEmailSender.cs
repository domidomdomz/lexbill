using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using Microsoft.Extensions.Options;

namespace LexBill.Api.Common.Email;

public sealed class SmtpEmailSender(IOptions<EmailOptions> options) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var opts = options.Value;
        var smtpOpts = opts.Smtp;

        var fromEmail = string.IsNullOrWhiteSpace(message.FromEmail) ? opts.FromEmail : message.FromEmail.Trim();
        var fromName = string.IsNullOrWhiteSpace(message.FromName) ? opts.FromName : message.FromName.Trim();

        using var mail = new MailMessage
        {
            From = string.IsNullOrWhiteSpace(fromName)
                ? new MailAddress(fromEmail)
                : new MailAddress(fromEmail, fromName),
            Subject = message.Subject,
            SubjectEncoding = Encoding.UTF8,
            Body = message.HtmlBody,
            BodyEncoding = Encoding.UTF8,
            IsBodyHtml = true,
        };

        mail.To.Add(string.IsNullOrWhiteSpace(message.ToName)
            ? new MailAddress(message.ToEmail)
            : new MailAddress(message.ToEmail, message.ToName));

        if (!string.IsNullOrWhiteSpace(message.TextBody))
        {
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                message.TextBody, Encoding.UTF8, MediaTypeNames.Text.Plain));
            mail.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(
                message.HtmlBody, Encoding.UTF8, MediaTypeNames.Text.Html));
        }

        using var client = new SmtpClient(smtpOpts.Host, smtpOpts.Port)
        {
            EnableSsl = smtpOpts.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
        };

        if (!string.IsNullOrWhiteSpace(smtpOpts.Username))
        {
            client.Credentials = new NetworkCredential(smtpOpts.Username, smtpOpts.Password);
        }

        await client.SendMailAsync(mail, ct);
        return new EmailSendResult("Smtp", null, null);
    }
}
