using System.Text.Json;
using System.Text.Json.Serialization;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;

namespace LexBill.Api.Common.Audit;

public sealed class DbAuditWriter(
    AppDbContext db,
    ITenantContext tenantContext,
    IClock clock,
    ILogger<DbAuditWriter> logger) : IAuditWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task WriteAsync(AuditEvent auditEvent, CancellationToken ct = default)
    {
        if (tenantContext.FirmId is not Guid firmId || firmId == Guid.Empty)
        {
            logger.LogWarning(
                "Skipping persistent audit write for {Action} on {EntityType} ({EntityId}) because no tenant context is active",
                auditEvent.Action,
                auditEvent.EntityType,
                auditEvent.EntityId);
            return;
        }

        string? metadataJson = null;
        if (auditEvent.Metadata is not null)
        {
            metadataJson = JsonSerializer.Serialize(auditEvent.Metadata, SerializerOptions);
        }

        var entry = new AuditEntry
        {
            Id = Guid.NewGuid(),
            FirmId = firmId,
            ActorUserId = tenantContext.UserId,
            ActorRole = tenantContext.Role,
            Action = auditEvent.Action,
            EntityType = auditEvent.EntityType,
            EntityId = auditEvent.EntityId,
            MetadataJson = metadataJson,
            OccurredAt = clock.UtcNow,
        };

        db.AuditEntries.Add(entry);
        await db.SaveChangesAsync(ct);

        logger.LogInformation(
            "Audit {Action} on {EntityType} ({EntityId}) by user {UserId} ({Role}) in firm {FirmId}",
            entry.Action,
            entry.EntityType,
            entry.EntityId,
            entry.ActorUserId,
            entry.ActorRole,
            entry.FirmId);
    }
}
