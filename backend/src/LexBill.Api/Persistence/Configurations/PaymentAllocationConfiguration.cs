using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class PaymentAllocationConfiguration : IEntityTypeConfiguration<PaymentAllocation>
{
    public void Configure(EntityTypeBuilder<PaymentAllocation> builder)
    {
        builder.ToTable("payment_allocations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Amount).HasPrecision(19, 4);
        builder.Property(x => x.ReversalReason).HasMaxLength(500);

        builder.HasIndex(x => x.FirmId);
        builder.HasIndex(x => new { x.FirmId, x.PaymentId });
        builder.HasIndex(x => new { x.FirmId, x.InvoiceId });

        builder.HasOne(x => x.Firm)
            .WithMany()
            .HasForeignKey(x => x.FirmId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Payment)
            .WithMany(p => p.Allocations)
            .HasForeignKey(x => x.PaymentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Invoice)
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.AllocatedByUser)
            .WithMany()
            .HasForeignKey(x => x.AllocatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(x => x.ReversedByUser)
            .WithMany()
            .HasForeignKey(x => x.ReversedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
