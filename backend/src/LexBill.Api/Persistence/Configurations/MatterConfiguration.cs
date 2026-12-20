using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class MatterConfiguration : IEntityTypeConfiguration<Matter>
{
    public void Configure(EntityTypeBuilder<Matter> builder)
    {
        builder.ToTable("matters");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Code).IsRequired().HasMaxLength(32);
        builder.Property(x => x.Title).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Description).HasMaxLength(2000);

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.BillingArrangement)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.FlatFeeAmount).HasPrecision(19, 4);
        builder.Property(x => x.RetainerTarget).HasPrecision(19, 4);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.Code }).IsUnique();

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ClientContact)
            .WithMany()
            .HasForeignKey(x => x.ClientContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ResponsibleAttorney)
            .WithMany()
            .HasForeignKey(x => x.ResponsibleAttorneyId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.PracticeArea)
            .WithMany()
            .HasForeignKey(x => x.PracticeAreaId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
