using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class AppUserConfiguration : IEntityTypeConfiguration<AppUser>
{
    public void Configure(EntityTypeBuilder<AppUser> builder)
    {
        builder.Property(x => x.FullName).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Role).IsRequired().HasMaxLength(50);
        builder.HasIndex(x => x.FirmId);

        builder.HasOne(x => x.Firm)
            .WithMany(f => f.Users)
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
