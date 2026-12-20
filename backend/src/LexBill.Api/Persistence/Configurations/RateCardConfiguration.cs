using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class RateCardConfiguration : IEntityTypeConfiguration<RateCard>
{
    public void Configure(EntityTypeBuilder<RateCard> builder)
    {
        builder.ToTable("rate_cards");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.HourlyRate).HasPrecision(19, 4);
        builder.Property(x => x.Notes).HasMaxLength(500);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.MatterId, x.UserId, x.EffectiveFrom });

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Matter)
            .WithMany()
            .HasForeignKey(x => x.MatterId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
