namespace LexBill.Api.Features.Payments;

public sealed record PaymentAllocationItemRequest(
    Guid InvoiceId,
    decimal Amount);

public sealed record CreatePaymentRequest(
    Guid ClientContactId,
    DateOnly PaymentDate,
    decimal Amount,
    string Method,
    string? Reference = null,
    string? Notes = null,
    IReadOnlyList<PaymentAllocationItemRequest>? Allocations = null);

public sealed record AllocatePaymentRequest(
    IReadOnlyList<PaymentAllocationItemRequest> Allocations,
    uint? ExpectedVersion = null);

public sealed record ReverseAllocationRequest(
    string? Reason = null,
    uint? ExpectedPaymentVersion = null);

public sealed record PaymentAllocationDto(
    Guid Id,
    Guid PaymentId,
    Guid InvoiceId,
    string? InvoiceNumber,
    string InvoiceStatus,
    decimal Amount,
    DateTimeOffset AllocatedAt,
    DateTimeOffset? ReversedAt,
    string? ReversalReason);

public sealed record PaymentDto(
    Guid Id,
    Guid ClientContactId,
    string? ClientName,
    DateOnly PaymentDate,
    decimal Amount,
    decimal AllocatedAmount,
    decimal UnallocatedAmount,
    string CurrencyCode,
    string Method,
    string? Reference,
    string? Notes,
    uint Version,
    IReadOnlyList<PaymentAllocationDto> Allocations,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record OpenInvoiceForPaymentDto(
    Guid Id,
    string? InvoiceNumber,
    string Status,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    DateOnly IssueDate,
    DateOnly DueDate,
    string CurrencyCode,
    decimal TotalAmount,
    decimal AllocatedAmount,
    decimal RemainingBalance);
