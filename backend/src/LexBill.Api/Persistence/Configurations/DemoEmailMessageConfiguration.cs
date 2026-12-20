using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LexBill.Api.Persistence.Configurations;

public sealed class DemoEmailMessageConfiguration : IEntityTypeConfiguration<DemoEmailMessage>
{
    public void Configure(EntityTypeBuilder<DemoEmailMessage> builder)
    {
        builder.ToTable("demo_email_messages");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.ToEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.ToName).HasMaxLength(200);
        builder.Property(x => x.FromEmail).HasMaxLength(320).IsRequired();
        builder.Property(x => x.FromName).HasMaxLength(200);
        builder.Property(x => x.Subject).HasMaxLength(500).IsRequired();
        builder.Property(x => x.HtmlBody).IsRequired();
        builder.Property(x => x.RelatedEntityType).HasMaxLength(100);

        builder.HasIndex(x => new { x.FirmId, x.CreatedAt });

        builder.HasOne(x => x.Invoice)
            .WithMany()
            .HasForeignKey(x => x.InvoiceId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
