using System.Globalization;
using System.Net;
using System.Net.Mail;
using LexBill.Api.Common.Audit;
using LexBill.Api.Common.Email;
using LexBill.Api.Common.Errors;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LexBill.Api.Features.Invoices;

public sealed record SendInvoiceRequest(
    string? ToEmail = null,
    string? Subject = null,
    string? Message = null);

public sealed record SendInvoiceResponse(
    InvoiceDetailDto Invoice,
    string DeliveryProvider,
    string RecipientEmail,
    Guid? DemoMessageId,
    string? ExternalMessageId);

public static class SendInvoice
{
    public static async Task<IResult> HandleAsync(
        Guid id,
        SendInvoiceRequest? request,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        IEmailSender emailSender,
        IOptions<EmailOptions> emailOptions,
        IAuditWriter audit,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();

        var invoice = await db.Invoices
            .Include(i => i.Matter)
            .Include(i => i.ClientContact)
            .Include(i => i.Lines.OrderBy(l => l.SortOrder))
            .FirstOrDefaultAsync(i => i.Id == id, ct);

        if (invoice is null)
        {
            return DomainError.NotFound("invoice.not_found", "Invoice not found.").ToHttpResult();
        }

        if (invoice.Status == InvoiceStatus.Draft)
        {
            return DomainError.Conflict(
                "invoice.not_finalized",
                "Finalize the invoice before sending.").ToHttpResult();
        }

        if (invoice.Status == InvoiceStatus.Void)
        {
            return DomainError.Conflict(
                "invoice.voided",
                "Voided invoices cannot be sent.").ToHttpResult();
        }

        var recipientEmail = string.IsNullOrWhiteSpace(request?.ToEmail)
            ? invoice.ClientContact?.Email?.Trim()
            : request.ToEmail.Trim();

        if (string.IsNullOrWhiteSpace(recipientEmail) || !IsValidEmail(recipientEmail))
        {
            return DomainError.Validation(
                "A valid recipient email address is required.",
                new Dictionary<string, string[]> { ["toEmail"] = ["Provide a valid recipient email address or set an email on the client contact."] })
                .ToHttpResult();
        }

        var firm = await db.Firms.AsNoTracking().FirstOrDefaultAsync(f => f.Id == firmId, ct);
        if (firm is null)
        {
            return DomainError.NotFound("firm.not_found", "Firm not found.").ToHttpResult();
        }

        var publicBaseUrl = (emailOptions.Value.PublicBaseUrl ?? "http://localhost:4200").TrimEnd('/');
        var clientViewUrl = $"{publicBaseUrl}/i/{invoice.PublicToken}";
        var pdfDownloadUrl = $"{publicBaseUrl}/api/public/invoices/{invoice.PublicToken}/pdf";

        var invoiceNumber = invoice.InvoiceNumber ?? invoice.Id.ToString("N")[..8].ToUpperInvariant();
        var subject = string.IsNullOrWhiteSpace(request?.Subject)
            ? $"Invoice {invoiceNumber} from {firm.Name}"
            : request.Subject.Trim();

        if (subject.Length > 500)
        {
            return DomainError.Validation("Email subject cannot exceed 500 characters.").ToHttpResult();
        }

        var customMessage = string.IsNullOrWhiteSpace(request?.Message) ? null : request.Message.Trim();
        var totalFormatted = FormatMoney(invoice.TotalAmount, invoice.CurrencyCode);
        var clientName = invoice.ClientContact?.DisplayName ?? "Client";
        var accent = string.IsNullOrWhiteSpace(firm.AccentColorHex) ? "#1E3A5F" : firm.AccentColorHex;

        var htmlBody = BuildHtmlBody(
            firm.Name,
            accent,
            clientName,
            invoiceNumber,
            invoice.Matter?.Title,
            invoice.IssueDate,
            invoice.DueDate,
            totalFormatted,
            customMessage,
            clientViewUrl,
            pdfDownloadUrl);

        var textBody = BuildTextBody(
            firm.Name,
            clientName,
            invoiceNumber,
            invoice.Matter?.Title,
            invoice.IssueDate,
            invoice.DueDate,
            totalFormatted,
            customMessage,
            clientViewUrl,
            pdfDownloadUrl);

        var sendResult = await emailSender.SendAsync(
            new EmailMessage(
                FirmId: firmId,
                IsDemoFirm: firm.IsDemo,
                ToEmail: recipientEmail,
                ToName: invoice.ClientContact?.DisplayName,
                Subject: subject,
                HtmlBody: htmlBody,
                TextBody: textBody,
                FromName: firm.Name,
                InvoiceId: invoice.Id,
                RelatedEntityType: nameof(Invoice),
                RelatedEntityId: invoice.Id),
            ct);

        var now = clock.UtcNow;
        if (invoice.Status == InvoiceStatus.Finalized)
        {
            invoice.Status = InvoiceStatus.Sent;
        }

        invoice.SentAt = now;
        invoice.UpdatedAt = now;
        await db.SaveChangesAsync(ct);

        await audit.WriteAsync(
            new AuditEvent(
                "invoice.sent",
                nameof(Invoice),
                invoice.Id,
                new
                {
                    invoice.InvoiceNumber,
                    RecipientEmail = recipientEmail,
                    DeliveryProvider = sendResult.Provider,
                    sendResult.DemoMessageId,
                    sendResult.ExternalMessageId,
                }),
            ct);

        var loaded = await InvoiceEndpoints.LoadDetailEntityAsync(db, invoice.Id, ct);
        return Results.Ok(new SendInvoiceResponse(
            InvoiceEndpoints.ToDetailDto(loaded!),
            sendResult.Provider,
            recipientEmail,
            sendResult.DemoMessageId,
            sendResult.ExternalMessageId));
    }

    private static bool IsValidEmail(string value)
    {
        try
        {
            var addr = new MailAddress(value);
            return string.Equals(addr.Address, value, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static string FormatMoney(decimal amount, string currencyCode) =>
        $"{currencyCode} {amount.ToString("N2", CultureInfo.InvariantCulture)}";

    private static string BuildHtmlBody(
        string firmName,
        string accentHex,
        string clientName,
        string invoiceNumber,
        string? matterTitle,
        DateOnly issueDate,
        DateOnly dueDate,
        string totalFormatted,
        string? customMessage,
        string clientViewUrl,
        string pdfDownloadUrl)
    {
        static string enc(string? value) => WebUtility.HtmlEncode(value) ?? string.Empty;
        var matterRow = string.IsNullOrWhiteSpace(matterTitle)
            ? string.Empty
            : $"<tr><td style=\"padding:6px 0;color:#64748b;\">Matter</td><td style=\"padding:6px 0;text-align:right;font-weight:600;\">{enc(matterTitle)}</td></tr>";
        var messageBlock = string.IsNullOrWhiteSpace(customMessage)
            ? string.Empty
            : $"<p style=\"margin:16px 0;line-height:1.6;color:#334155;\">{enc(customMessage)}</p>";

        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <body style="margin:0;padding:24px;background:#f8fafc;font-family:-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,sans-serif;color:#0f172a;">
              <div style="max-width:600px;margin:0 auto;background:#ffffff;border:1px solid #e2e8f0;border-radius:10px;overflow:hidden;">
                <div style="background:{enc(accentHex)};color:#ffffff;padding:20px 24px;">
                  <h1 style="margin:0;font-size:20px;font-weight:600;">{enc(firmName)}</h1>
                  <p style="margin:4px 0 0;font-size:14px;opacity:0.9;">Invoice {enc(invoiceNumber)}</p>
                </div>
                <div style="padding:24px;">
                  <p style="margin:0 0 16px;font-size:15px;">Hello {enc(clientName)},</p>
                  <p style="margin:0 0 16px;line-height:1.6;color:#334155;">Please find your invoice summary below.</p>
                  {messageBlock}
                  <table style="width:100%;border-collapse:collapse;margin:16px 0;font-size:14px;">
                    <tr><td style="padding:6px 0;color:#64748b;">Invoice Number</td><td style="padding:6px 0;text-align:right;font-weight:600;">{enc(invoiceNumber)}</td></tr>
                    {matterRow}
                    <tr><td style="padding:6px 0;color:#64748b;">Issue Date</td><td style="padding:6px 0;text-align:right;">{issueDate:yyyy-MM-dd}</td></tr>
                    <tr><td style="padding:6px 0;color:#64748b;">Due Date</td><td style="padding:6px 0;text-align:right;">{dueDate:yyyy-MM-dd}</td></tr>
                    <tr style="border-top:1px solid #e2e8f0;"><td style="padding:10px 0;font-weight:700;">Amount Due</td><td style="padding:10px 0;text-align:right;font-weight:700;font-size:16px;">{enc(totalFormatted)}</td></tr>
                  </table>
                  <div style="margin:24px 0 8px;">
                    <a href="{enc(clientViewUrl)}" style="display:inline-block;background:{enc(accentHex)};color:#ffffff;text-decoration:none;padding:12px 20px;border-radius:6px;font-weight:600;font-size:14px;">View Invoice Online</a>
                    <a href="{enc(pdfDownloadUrl)}" style="display:inline-block;margin-left:12px;color:{enc(accentHex)};text-decoration:underline;font-size:14px;">Download PDF</a>
                  </div>
                </div>
              </div>
            </body>
            </html>
            """;
    }

    private static string BuildTextBody(
        string firmName,
        string clientName,
        string invoiceNumber,
        string? matterTitle,
        DateOnly issueDate,
        DateOnly dueDate,
        string totalFormatted,
        string? customMessage,
        string clientViewUrl,
        string pdfDownloadUrl)
    {
        var lines = new List<string>
        {
            $"{firmName} - Invoice {invoiceNumber}",
            string.Empty,
            $"Hello {clientName},",
            string.Empty,
            "Please find your invoice summary below.",
        };

        if (!string.IsNullOrWhiteSpace(customMessage))
        {
            lines.Add(string.Empty);
            lines.Add(customMessage);
        }

        lines.Add(string.Empty);
        lines.Add($"Invoice Number: {invoiceNumber}");
        if (!string.IsNullOrWhiteSpace(matterTitle))
        {
            lines.Add($"Matter: {matterTitle}");
        }

        lines.Add($"Issue Date: {issueDate:yyyy-MM-dd}");
        lines.Add($"Due Date: {dueDate:yyyy-MM-dd}");
        lines.Add($"Amount Due: {totalFormatted}");
        lines.Add(string.Empty);
        lines.Add($"View Invoice Online: {clientViewUrl}");
        lines.Add($"Download PDF: {pdfDownloadUrl}");

        return string.Join(Environment.NewLine, lines);
    }
}
