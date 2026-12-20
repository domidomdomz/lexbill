using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace LexBill.Api.Common.Email;

public sealed class ResendEmailSender(
    HttpClient httpClient,
    IOptions<EmailOptions> options) : IEmailSender
{
    public async Task<EmailSendResult> SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        var opts = options.Value;
        var apiKey = opts.Resend.ApiKey;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Email:Resend:ApiKey is not configured.");
        }

        var fromEmail = string.IsNullOrWhiteSpace(message.FromEmail) ? opts.FromEmail : message.FromEmail.Trim();
        var fromName = string.IsNullOrWhiteSpace(message.FromName) ? opts.FromName : message.FromName.Trim();
        var fromHeader = string.IsNullOrWhiteSpace(fromName) ? fromEmail : $"{fromName} <{fromEmail}>";

        var baseUrl = string.IsNullOrWhiteSpace(opts.Resend.BaseUrl)
            ? "https://api.resend.com"
            : opts.Resend.BaseUrl.TrimEnd('/');

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/emails");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new ResendSendRequest(
            From: fromHeader,
            To: [message.ToEmail],
            Subject: message.Subject,
            Html: message.HtmlBody,
            Text: message.TextBody));

        using var response = await httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException(
                $"Resend email delivery failed with status {(int)response.StatusCode}: {body}");
        }

        var payload = await response.Content.ReadFromJsonAsync<ResendSendResponse>(ct);
        return new EmailSendResult("Resend", payload?.Id, null);
    }

    private sealed record ResendSendRequest(
        [property: JsonPropertyName("from")] string From,
        [property: JsonPropertyName("to")] IReadOnlyList<string> To,
        [property: JsonPropertyName("subject")] string Subject,
        [property: JsonPropertyName("html")] string Html,
        [property: JsonPropertyName("text")] string? Text);

    private sealed record ResendSendResponse(
        [property: JsonPropertyName("id")] string? Id);
}
