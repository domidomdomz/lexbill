using System.Reflection;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Persistence;

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    ITenantContext tenantContext) : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>(options)
{
    private static readonly MethodInfo ApplyTenantFilterMethod = typeof(AppDbContext)
        .GetMethod(nameof(ApplyTenantQueryFilter), BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly ITenantContext _tenantContext = tenantContext;

    public DbSet<Firm> Firms => Set<Firm>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<PracticeArea> PracticeAreas => Set<PracticeArea>();
    public DbSet<LeadStage> LeadStages => Set<LeadStage>();
    public DbSet<Contact> Contacts => Set<Contact>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<ActivityNote> ActivityNotes => Set<ActivityNote>();
    public DbSet<Matter> Matters => Set<Matter>();
    public DbSet<MatterParty> MatterParties => Set<MatterParty>();
    public DbSet<RateCard> RateCards => Set<RateCard>();
    public DbSet<TimeEntry> TimeEntries => Set<TimeEntry>();
    public DbSet<Attachment> Attachments => Set<Attachment>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceLine> InvoiceLines => Set<InvoiceLine>();
    public DbSet<InvoiceCounter> InvoiceCounters => Set<InvoiceCounter>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<DemoEmailMessage> DemoEmailMessages => Set<DemoEmailMessage>();
    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasPostgresExtension("pg_trgm");
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var entityType in builder.Model.GetEntityTypes())
        {
            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                ApplyTenantFilterMethod
                    .MakeGenericMethod(entityType.ClrType)
                    .Invoke(this, [builder]);
            }
        }
    }

    private void ApplyTenantQueryFilter<TEntity>(ModelBuilder builder)
        where TEntity : class, ITenantOwned
    {
        builder.Entity<TEntity>()
            .HasQueryFilter(e => _tenantContext.FirmId != null && e.FirmId == _tenantContext.FirmId);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnforceTenantIsolation();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnforceTenantIsolation();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void EnforceTenantIsolation()
    {
        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            if (entry.State == EntityState.Added)
            {
                if (entry.Entity.FirmId == Guid.Empty)
                {
                    entry.Entity.FirmId = _tenantContext.RequireFirmId();
                }
                else if (_tenantContext.FirmId is Guid currentFirmId && entry.Entity.FirmId != currentFirmId)
                {
                    throw new InvalidOperationException(
                        $"Cross-tenant write blocked: cannot insert {entry.Metadata.Name} for firm {entry.Entity.FirmId} under firm {currentFirmId}.");
                }
            }
            else if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                if (_tenantContext.FirmId is not Guid currentFirmId || entry.Entity.FirmId != currentFirmId)
                {
                    throw new InvalidOperationException(
                        $"Cross-tenant write blocked: cannot modify or delete {entry.Metadata.Name} outside tenant context.");
                }

                var originalFirmId = entry.OriginalValues.GetValue<Guid>(nameof(ITenantOwned.FirmId));
                if (originalFirmId != currentFirmId)
                {
                    throw new InvalidOperationException(
                        $"Cross-tenant write blocked: original FirmId mismatch on {entry.Metadata.Name}.");
                }
            }
        }
    }
}
