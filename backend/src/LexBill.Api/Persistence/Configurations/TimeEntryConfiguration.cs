using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class TimeEntryConfiguration : IEntityTypeConfiguration<TimeEntry>
{
    public void Configure(EntityTypeBuilder<TimeEntry> builder)
    {
        builder.ToTable("time_entries");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.RawHours).HasPrecision(6, 2);
        builder.Property(x => x.RoundedHours).HasPrecision(6, 2);
        builder.Property(x => x.HourlyRate).HasPrecision(19, 4);
        builder.Property(x => x.Amount).HasPrecision(19, 4);

        builder.Ignore(x => x.IsRunning);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.MatterId, x.EntryDate });
        builder.HasIndex(x => new { x.FirmId, x.UserId, x.EntryDate });
        builder.HasIndex(x => new { x.FirmId, x.InvoiceLineId });

        // Enforce at most one running timer per user per firm at the database level.
        builder.HasIndex(x => new { x.FirmId, x.UserId })
            .HasDatabaseName("ix_time_entries_active_timer_per_user")
            .IsUnique()
            .HasFilter("\"TimerStartedAt\" IS NOT NULL AND \"TimerStoppedAt\" IS NULL");

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Matter)
            .WithMany()
            .HasForeignKey(x => x.MatterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
