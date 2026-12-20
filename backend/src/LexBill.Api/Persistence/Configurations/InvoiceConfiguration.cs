using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.InvoiceNumber).HasMaxLength(50);
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(20)
            .IsRequired();

        builder.Property(x => x.CurrencyCode).HasMaxLength(3).IsRequired();
        builder.Property(x => x.TaxLabel).HasMaxLength(50).IsRequired();
        builder.Property(x => x.TaxPercent).HasPrecision(5, 2);
        builder.Property(x => x.Subtotal).HasPrecision(19, 4);
        builder.Property(x => x.DiscountAmount).HasPrecision(19, 4);
        builder.Property(x => x.TaxableAmount).HasPrecision(19, 4);
        builder.Property(x => x.TaxAmount).HasPrecision(19, 4);
        builder.Property(x => x.TotalAmount).HasPrecision(19, 4);
        builder.Property(x => x.Notes).HasMaxLength(4000);
        builder.Property(x => x.PaymentInstructions).HasMaxLength(2000);
        builder.Property(x => x.PublicToken).HasMaxLength(128);
        builder.Property(x => x.VoidReason).HasMaxLength(500);

        // PostgreSQL xmin optimistic concurrency token
        builder.Property(x => x.Version).IsRowVersion();

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.MatterId, x.IssueDate });
        builder.HasIndex(x => new { x.FirmId, x.ClientContactId, x.Status });
        builder.HasIndex(x => new { x.FirmId, x.InvoiceNumber })
            .IsUnique()
            .HasFilter("\"InvoiceNumber\" IS NOT NULL");
        builder.HasIndex(x => x.PublicToken)
            .IsUnique()
            .HasFilter("\"PublicToken\" IS NOT NULL");

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Matter)
            .WithMany()
            .HasForeignKey(x => x.MatterId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ClientContact)
            .WithMany()
            .HasForeignKey(x => x.ClientContactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.PdfAttachment)
            .WithMany()
            .HasForeignKey(x => x.PdfAttachmentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(x => x.CreatedByUser)
            .WithMany()
            .HasForeignKey(x => x.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
