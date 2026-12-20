using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.Extensions.Options;

namespace LexBill.Api.Common.Email;

public sealed class DemoOutboxEmailSender(
    AppDbContext db,
    IClock clock,
    IOptions<EmailOptions> options) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var opts = options.Value;
        var fromEmail = string.IsNullOrWhiteSpace(message.FromEmail) ? opts.FromEmail : message.FromEmail.Trim();
        var fromName = string.IsNullOrWhiteSpace(message.FromName) ? opts.FromName : message.FromName.Trim();

        var record = new DemoEmailMessage
        {
            Id = Guid.NewGuid(),
            FirmId = message.FirmId,
            InvoiceId = message.InvoiceId,
            ToEmail = message.ToEmail,
            ToName = message.ToName,
            FromEmail = fromEmail,
            FromName = fromName,
            Subject = message.Subject,
            HtmlBody = message.HtmlBody,
            TextBody = message.TextBody,
            RelatedEntityType = message.RelatedEntityType,
            RelatedEntityId = message.RelatedEntityId,
            CreatedAt = clock.UtcNow,
        };

        db.DemoEmailMessages.Add(record);
        await db.SaveChangesAsync(ct);

        return new EmailSendResult("DemoOutbox", null, record.Id);
    }
}
