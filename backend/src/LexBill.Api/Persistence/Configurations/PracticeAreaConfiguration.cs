using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class PracticeAreaConfiguration : IEntityTypeConfiguration<PracticeArea>
{
    public void Configure(EntityTypeBuilder<PracticeArea> builder)
    {
        builder.ToTable("practice_areas");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.Name }).IsUnique();

        builder.HasOne(x => x.Firm)
            .WithMany(f => f.PracticeAreas)
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
