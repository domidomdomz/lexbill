using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.ToTable("audit_entries");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ActorRole).HasMaxLength(64);
        builder.Property(x => x.Action).HasMaxLength(128).IsRequired();
        builder.Property(x => x.EntityType).HasMaxLength(100).IsRequired();

        builder.HasIndex(x => new { x.FirmId, x.OccurredAt });
        builder.HasIndex(x => new { x.FirmId, x.EntityType, x.EntityId });
        builder.HasIndex(x => new { x.FirmId, x.Action });
        builder.HasIndex(x => new { x.FirmId, x.ActorUserId });

        builder.HasOne(x => x.ActorUser)
            .WithMany()
            .HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
