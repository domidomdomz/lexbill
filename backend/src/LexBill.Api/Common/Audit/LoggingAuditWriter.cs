using LexBill.Api.Common.Tenancy;

namespace LexBill.Api.Common.Audit;

public sealed class LoggingAuditWriter(
    ITenantContext tenantContext,
    ILogger<LoggingAuditWriter> logger) : IAuditWriter
{
    public Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        logger.LogInformation(
            "Audit {Action} on {EntityType} ({EntityId}) by user {UserId} in firm {FirmId}",
            auditEvent.Action,
            auditEvent.EntityType,
            auditEvent.EntityId,
            tenantContext.UserId,
            tenantContext.FirmId);

        return Task.CompletedTask;
    }
}
