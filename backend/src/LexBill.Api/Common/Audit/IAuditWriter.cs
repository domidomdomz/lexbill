namespace LexBill.Api.Common.Audit;

public sealed record AuditEvent(
    string Action,
    string EntityType,
    Guid? EntityId,
    object? Metadata = null);

public interface IAuditWriter
{
    Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default);
}
