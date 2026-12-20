using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class ActivityNoteConfiguration : IEntityTypeConfiguration<ActivityNote>
{
    public void Configure(EntityTypeBuilder<ActivityNote> builder)
    {
        builder.ToTable("activity_notes");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Body).IsRequired().HasMaxLength(4000);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.LeadId, x.CreatedAt });

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Lead)
            .WithMany(l => l.ActivityNotes)
            .HasForeignKey(x => x.LeadId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.AuthorUser)
            .WithMany()
            .HasForeignKey(x => x.AuthorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
