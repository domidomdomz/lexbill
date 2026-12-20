using Microsoft.Extensions.Options;

namespace LexBill.Api.Common.Email;

public sealed record EmailMessage(
    Guid FirmId,
    bool IsDemoFirm,
    string ToEmail,
    string? ToName,
    string Subject,
    string HtmlBody,
    string? TextBody = null,
    string? FromEmail = null,
    string? FromName = null,
    Guid? InvoiceId = null,
    string? RelatedEntityType = null,
    Guid? RelatedEntityId = null);

public sealed record EmailSendResult(
    string Provider,
    string? ExternalMessageId = null,
    Guid? DemoMessageId = null);

public interface IEmailSender
{
    Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default);
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";

    public string Provider { get; set; } = "Smtp";
    public string FromEmail { get; set; } = "billing@lexbill.local";
    public string FromName { get; set; } = "LexBill";
    public string PublicBaseUrl { get; set; } = "http://localhost:4200";
    public ResendOptions Resend { get; set; } = new();
    public SmtpOptions Smtp { get; set; } = new();
}

public sealed class ResendOptions
{
    public string? ApiKey { get; set; }
    public string BaseUrl { get; set; } = "https://api.resend.com";
}

public sealed class SmtpOptions
{
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 1025;
    public bool UseSsl { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
}

public sealed class RoutingEmailSender(
    DemoOutboxEmailSender demoOutbox,
    ResendEmailSender resend,
    SmtpEmailSender smtp,
    IOptions<EmailOptions> options) : IEmailSender
{
    public Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (message.IsDemoFirm)
        {
            return demoOutbox.SendAsync(message, ct);
        }

        if (string.Equals(options.Value.Provider, "Resend", StringComparison.OrdinalIgnoreCase))
        {
            return resend.SendAsync(message, ct);
        }

        return smtp.SendAsync(message, ct);
    }
}
