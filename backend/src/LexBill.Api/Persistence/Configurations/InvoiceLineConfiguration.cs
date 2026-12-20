using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("invoice_lines");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.LineType)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.Description).HasMaxLength(2000).IsRequired();
        builder.Property(x => x.Quantity).HasPrecision(10, 2);
        builder.Property(x => x.UnitPrice).HasPrecision(19, 4);
        builder.Property(x => x.Amount).HasPrecision(19, 4);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.InvoiceId, x.SortOrder });

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Invoice)
            .WithMany(i => i.Lines)
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
