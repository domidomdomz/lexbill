namespace LexBill.Api.Common.Payments;

public sealed record PaymentIntentRequest(
    Guid InvoiceId,
    decimal Amount,
    string CurrencyCode,
    string? CustomerEmail = null,
    string? ReturnUrl = null);

public sealed record PaymentIntentResult(
    bool IsAvailable,
    string ProviderName,
    string? CheckoutUrl = null,
    string? ExternalReference = null,
    string? Message = null);

/// <summary>
/// Extension seam for future online payment providers (e.g. Stripe, PayMongo) on /i/:token.
/// In v1, payments are recorded manually inside the firm workspace.
/// </summary>
public interface IPaymentProvider
{
    string ProviderName { get; }
    bool IsOnlineCheckoutEnabled { get; }

    Task<PaymentIntentResult> CreateCheckoutIntentAsync(
        PaymentIntentRequest request,
        CancellationToken ct = default);
}

public sealed class ManualPaymentProvider : IPaymentProvider
{
    public string ProviderName => "Manual";
    public bool IsOnlineCheckoutEnabled => false;

    public Task<PaymentIntentResult> CreateCheckoutIntentAsync(
        PaymentIntentRequest request,
        CancellationToken ct = default)
    {
        return Task.FromResult(new PaymentIntentResult(
            IsAvailable: false,
            ProviderName: ProviderName,
            Message: "Online card checkout is not enabled in v1. Record payments manually in the workspace."));
    }
}
