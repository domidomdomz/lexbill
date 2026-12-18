using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class FirmConfiguration : IEntityTypeConfiguration<Firm>
{
    public void Configure(EntityTypeBuilder<Firm> builder)
    {
        builder.ToTable("firms");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Name).IsRequired().HasMaxLength(200);
        builder.Property(x => x.Address).HasMaxLength(500);
        builder.Property(x => x.TaxId).HasMaxLength(100);
        builder.Property(x => x.AccentColorHex).IsRequired().HasMaxLength(7);
        builder.Property(x => x.CurrencyCode).IsRequired().HasMaxLength(3);
        builder.Property(x => x.TaxLabel).IsRequired().HasMaxLength(50);
        builder.Property(x => x.TaxPercent).HasColumnType("numeric(5,2)");
        builder.Property(x => x.TimeIncrementHours).HasColumnType("numeric(6,2)");
        builder.Property(x => x.InvoicePrefix).IsRequired().HasMaxLength(20);
        builder.Property(x => x.PaymentInstructions).HasMaxLength(2000);
    }
}
