using System.Security.Cryptography;
using System.Text.Json;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Pdf;
using LexBill.Api.Common.Storage;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Persistence.Seeding;

public sealed class DemoFirmSeeder(
    AppDbContext db,
    UserManager<AppUser> userManager,
    IInvoicePdfGenerator pdfGenerator,
    IFileStorage fileStorage,
    IClock clock)
{
    public static readonly Guid DemoFirmId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public const string DemoFirmName = "Vanguard & Reyes Law LLP";
    public const string DemoPassword = "DemoUser123!";

    public const string AdminEmail = "admin@vanguardreyes.demo";
    public const string AttorneyEmail = "attorney@vanguardreyes.demo";
    public const string BillingEmail = "billing@vanguardreyes.demo";
    public const string StaffEmail = "staff@vanguardreyes.demo";

    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    public async Task<Guid> SeedIfMissingAsync(CancellationToken ct = default)
    {
        var existingId = await db.Firms.AsNoTracking()
            .Where(f => f.Id == DemoFirmId || f.IsDemo)
            .Select(f => (Guid?)f.Id)
            .FirstOrDefaultAsync(ct);

        if (existingId.HasValue)
        {
            return existingId.Value;
        }

        await SeedLock.WaitAsync(ct);
        try
        {
            existingId = await db.Firms.AsNoTracking()
                .Where(f => f.Id == DemoFirmId || f.IsDemo)
                .Select(f => (Guid?)f.Id)
                .FirstOrDefaultAsync(ct);

            if (existingId.HasValue)
            {
                return existingId.Value;
            }

            await SeedCoreAsync(ct);
            return DemoFirmId;
        }
        finally
        {
            SeedLock.Release();
        }
    }

    public async Task<Guid> ResetAsync(CancellationToken ct = default)
    {
        await SeedLock.WaitAsync(ct);
        try
        {
            var demoFirmIds = await db.Firms.AsNoTracking()
                .Where(f => f.Id == DemoFirmId || f.IsDemo)
                .Select(f => f.Id)
                .ToListAsync(ct);

            if (demoFirmIds.Count > 0)
            {
                await using var deleteTx = await db.Database.BeginTransactionAsync(ct);

                foreach (var firmId in demoFirmIds)
                {
                    await DeleteFirmDataAsync(firmId, ct);
                }

                await deleteTx.CommitAsync(ct);
            }

            db.ChangeTracker.Clear();
            await SeedCoreAsync(ct);
            return DemoFirmId;
        }
        finally
        {
            SeedLock.Release();
        }
    }

    private async Task DeleteFirmDataAsync(Guid firmId, CancellationToken ct)
    {
        await db.PaymentAllocations.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Payments.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.DemoEmailMessages.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.TimeEntries.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Expenses.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.InvoiceLines.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Invoices.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.InvoiceCounters.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Attachments.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.RateCards.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.MatterParties.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Matters.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.ActivityNotes.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Leads.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Contacts.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.PracticeAreas.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.LeadStages.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.AuditEntries.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.RefreshTokens.IgnoreQueryFilters().Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Users.Where(x => x.FirmId == firmId).ExecuteDeleteAsync(ct);
        await db.Firms.Where(x => x.Id == firmId).ExecuteDeleteAsync(ct);
    }

    private async Task SeedCoreAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // 1. Firm
        var firm = new Firm
        {
            Id = DemoFirmId,
            Name = DemoFirmName,
            Address = "500 Market Street, Suite 1800, San Francisco, CA 94105",
            TaxId = "94-3829104",
            AccentColorHex = "#1E3A5F",
            CurrencyCode = "USD",
            TaxLabel = "Tax",
            TaxPercent = 0m,
            TimeIncrementHours = 0.10m,
            InvoicePrefix = "VR-",
            PaymentTermsDays = 30,
            PaymentInstructions = "ACH / Wire to Vanguard & Reyes Law LLP Operating Account (Routing: 021000021, Account: ****4819). Please reference your invoice number.",
            IsDemo = true,
            CreatedAt = now.AddDays(-120),
            UpdatedAt = now,
        };
        db.Firms.Add(firm);

        // 2. Practice Areas
        var paCorporate = new PracticeArea { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Corporate & Commercial", IsActive = true, SortOrder = 1, CreatedAt = now };
        var paLitigation = new PracticeArea { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Commercial Litigation", IsActive = true, SortOrder = 2, CreatedAt = now };
        var paIp = new PracticeArea { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Intellectual Property", IsActive = true, SortOrder = 3, CreatedAt = now };
        var paEmployment = new PracticeArea { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Employment & Labor", IsActive = true, SortOrder = 4, CreatedAt = now };
        var paRealEstate = new PracticeArea { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Real Estate", IsActive = true, SortOrder = 5, CreatedAt = now };
        db.PracticeAreas.AddRange(paCorporate, paLitigation, paIp, paEmployment, paRealEstate);

        // 3. Lead Stages
        var stageNew = new LeadStage { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "New Inquiry", SortOrder = 1, IsWon = false, IsLost = false, CreatedAt = now };
        var stageConsult = new LeadStage { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Consultation Scheduled", SortOrder = 2, IsWon = false, IsLost = false, CreatedAt = now };
        var stageProposal = new LeadStage { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Proposal Sent", SortOrder = 3, IsWon = false, IsLost = false, CreatedAt = now };
        var stageRetained = new LeadStage { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Retained", SortOrder = 4, IsWon = true, IsLost = false, CreatedAt = now };
        var stageLost = new LeadStage { Id = Guid.NewGuid(), FirmId = DemoFirmId, Name = "Lost", SortOrder = 5, IsWon = false, IsLost = true, CreatedAt = now };
        db.LeadStages.AddRange(stageNew, stageConsult, stageProposal, stageRetained, stageLost);

        await db.SaveChangesAsync(ct);

        // 4. Users via UserManager
        var adminUser = await CreateDemoUserAsync(AdminEmail, "Elena Vanguard", AuthPolicies.FirmAdmin, now.AddDays(-120));
        var attorneyUser = await CreateDemoUserAsync(AttorneyEmail, "Mateo Reyes", AuthPolicies.Attorney, now.AddDays(-110));
        var billingUser = await CreateDemoUserAsync(BillingEmail, "Claire Morales", AuthPolicies.Billing, now.AddDays(-100));
        var staffUser = await CreateDemoUserAsync(StaffEmail, "Jordan Kim", AuthPolicies.Staff, now.AddDays(-90));

        // 5. Contacts
        var meridian = new Contact
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Type = ContactType.Organization,
            DisplayName = "Meridian Biotech Inc.",
            OrganizationName = "Meridian Biotech Inc.",
            Email = "legal@meridianbiotech.example",
            Phone = "(415) 555-0142",
            Address = "1200 Gateway Blvd, South San Francisco, CA 94080",
            Notes = "Series C life sciences client; primary counsel for licensing and corporate governance.",
            CreatedAt = now.AddDays(-95),
            UpdatedAt = now.AddDays(-10),
        };
        var horizon = new Contact
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Type = ContactType.Organization,
            DisplayName = "Horizon Logistics Group",
            OrganizationName = "Horizon Logistics Group",
            Email = "ap@horizonlogistics.example",
            Phone = "(510) 555-0188",
            Address = "880 Harbor Way, Oakland, CA 94607",
            Notes = "Regional freight operator; commercial disputes and lease negotiations.",
            CreatedAt = now.AddDays(-85),
            UpdatedAt = now.AddDays(-5),
        };
        var claraChen = new Contact
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Type = ContactType.Person,
            DisplayName = "Clara Chen",
            FirstName = "Clara",
            LastName = "Chen",
            Email = "clara.chen@pacificsolar.example",
            Phone = "(650) 555-0194",
            Address = "420 University Ave, Palo Alto, CA 94301",
            Notes = "Founder of Pacific Solar Ventures; referred by Meridian Biotech CFO.",
            CreatedAt = now.AddDays(-40),
            UpdatedAt = now.AddDays(-2),
        };
        var apexRobotics = new Contact
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Type = ContactType.Organization,
            DisplayName = "Apex Robotics Corp",
            OrganizationName = "Apex Robotics Corp",
            Email = "counsel@apexrobotics.example",
            Phone = "(408) 555-0171",
            Address = "2400 Innovation Pkwy, San Jose, CA 95134",
            Notes = "Adverse party in Horizon Logistics supply contract dispute.",
            CreatedAt = now.AddDays(-70),
            UpdatedAt = now.AddDays(-70),
        };
        var northstar = new Contact
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Type = ContactType.Organization,
            DisplayName = "Northstar Cloud Systems",
            OrganizationName = "Northstar Cloud Systems",
            Email = "finance@northstarcloud.example",
            Phone = "(206) 555-0163",
            Address = "701 Fifth Ave, Suite 2200, Seattle, WA 98104",
            Notes = "Prospective SaaS client exploring trademark portfolio audit.",
            CreatedAt = now.AddDays(-18),
            UpdatedAt = now.AddDays(-3),
        };
        db.Contacts.AddRange(meridian, horizon, claraChen, apexRobotics, northstar);

        // 6. Leads & Activity Notes
        var lead1 = new Lead
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            ContactId = northstar.Id,
            LeadStageId = stageProposal.Id,
            AssignedAttorneyId = attorneyUser.Id,
            Title = "Northstar Trademark Portfolio Audit",
            EstimatedValue = 18500m,
            Source = "Website Inquiry",
            Description = "Comprehensive USPTO & Madrid Protocol clearance and filing plan for 6 product marks.",
            CreatedAt = now.AddDays(-16),
            UpdatedAt = now.AddDays(-2),
        };
        var lead2 = new Lead
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            ContactId = claraChen.Id,
            LeadStageId = stageConsult.Id,
            AssignedAttorneyId = adminUser.Id,
            Title = "Pacific Solar Series A Financing",
            EstimatedValue = 35000m,
            Source = "Client Referral",
            Description = "Lead company counsel for $12M Series A preferred stock financing.",
            CreatedAt = now.AddDays(-9),
            UpdatedAt = now.AddDays(-1),
        };
        var lead3 = new Lead
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            ContactId = meridian.Id,
            LeadStageId = stageRetained.Id,
            AssignedAttorneyId = adminUser.Id,
            Title = "Meridian EU Distribution Agreement",
            EstimatedValue = 24000m,
            Source = "Existing Client",
            Description = "Cross-border master distribution agreement and regulatory annex.",
            CreatedAt = now.AddDays(-65),
            UpdatedAt = now.AddDays(-58),
        };
        db.Leads.AddRange(lead1, lead2, lead3);

        db.ActivityNotes.AddRange(
            new ActivityNote
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                LeadId = lead1.Id,
                AuthorUserId = attorneyUser.Id,
                Body = "Completed initial scoping call with VP of Legal. Sent flat-fee + capped hourly engagement proposal.",
                CreatedAt = now.AddDays(-3),
            },
            new ActivityNote
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                LeadId = lead2.Id,
                AuthorUserId = adminUser.Id,
                Body = "Conflict check cleared. Scheduled term sheet review with Clara Chen for Thursday at 2:00 PM.",
                CreatedAt = now.AddDays(-1),
            });

        // 7. Matters & Matter Parties
        var matter1 = new Matter
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Code = "MAT-0001",
            Title = "Meridian Biotech — Series C Governance & Licensing",
            Description = "Ongoing corporate governance, board consents, and IP licensing counsel.",
            ClientContactId = meridian.Id,
            ResponsibleAttorneyId = adminUser.Id,
            PracticeAreaId = paCorporate.Id,
            Status = MatterStatus.Open,
            BillingArrangement = BillingArrangement.Hourly,
            OpenedDate = today.AddDays(-90),
            CreatedAt = now.AddDays(-90),
            UpdatedAt = now.AddDays(-2),
        };
        var matter2 = new Matter
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Code = "MAT-0002",
            Title = "Horizon Logistics v. Apex Robotics",
            Description = "Breach of warehouse automation supply agreement and indemnity claim.",
            ClientContactId = horizon.Id,
            ResponsibleAttorneyId = attorneyUser.Id,
            PracticeAreaId = paLitigation.Id,
            Status = MatterStatus.Open,
            BillingArrangement = BillingArrangement.Hourly,
            OpenedDate = today.AddDays(-75),
            CreatedAt = now.AddDays(-75),
            UpdatedAt = now.AddDays(-1),
        };
        var matter3 = new Matter
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Code = "MAT-0003",
            Title = "Clara Chen — Executive Employment Agreement",
            Description = "Negotiation of founder equity vesting and executive severance terms.",
            ClientContactId = claraChen.Id,
            ResponsibleAttorneyId = attorneyUser.Id,
            PracticeAreaId = paEmployment.Id,
            Status = MatterStatus.Open,
            BillingArrangement = BillingArrangement.FlatFee,
            FlatFeeAmount = 4500m,
            OpenedDate = today.AddDays(-30),
            CreatedAt = now.AddDays(-30),
            UpdatedAt = now.AddDays(-4),
        };
        db.Matters.AddRange(matter1, matter2, matter3);

        db.MatterParties.AddRange(
            new MatterParty
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                MatterId = matter1.Id,
                ContactId = meridian.Id,
                Name = meridian.DisplayName,
                Role = MatterPartyRole.Client,
                CreatedAt = now.AddDays(-90),
            },
            new MatterParty
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                MatterId = matter2.Id,
                ContactId = horizon.Id,
                Name = horizon.DisplayName,
                Role = MatterPartyRole.Client,
                CreatedAt = now.AddDays(-75),
            },
            new MatterParty
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                MatterId = matter2.Id,
                ContactId = apexRobotics.Id,
                Name = apexRobotics.DisplayName,
                Role = MatterPartyRole.OpposingParty,
                Notes = "Named defendant in Northern District of California filing.",
                CreatedAt = now.AddDays(-75),
            },
            new MatterParty
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                MatterId = matter2.Id,
                Name = "David Holloway, Esq. (Holloway & Vance LLP)",
                Role = MatterPartyRole.OpposingCounsel,
                CreatedAt = now.AddDays(-70),
            });

        // 8. Rate Cards
        db.RateCards.AddRange(
            new RateCard
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                HourlyRate = 375m,
                EffectiveFrom = today.AddDays(-180),
                Notes = "Firm standard default hourly rate.",
                CreatedAt = now.AddDays(-120),
                UpdatedAt = now.AddDays(-120),
            },
            new RateCard
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                UserId = adminUser.Id,
                HourlyRate = 550m,
                EffectiveFrom = today.AddDays(-180),
                Notes = "Managing Partner standard rate.",
                CreatedAt = now.AddDays(-120),
                UpdatedAt = now.AddDays(-120),
            },
            new RateCard
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                UserId = attorneyUser.Id,
                HourlyRate = 425m,
                EffectiveFrom = today.AddDays(-180),
                Notes = "Senior Litigation Counsel rate.",
                CreatedAt = now.AddDays(-110),
                UpdatedAt = now.AddDays(-110),
            },
            new RateCard
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                MatterId = matter2.Id,
                UserId = attorneyUser.Id,
                HourlyRate = 450m,
                EffectiveFrom = today.AddDays(-75),
                Notes = "Complex litigation matter rate override.",
                CreatedAt = now.AddDays(-75),
                UpdatedAt = now.AddDays(-75),
            });

        // 9. Invoices + Lines + Time Entries + Expenses
        var firmSnapshot = new FirmInvoiceSnapshot(
            firm.Name,
            firm.Address,
            firm.TaxId,
            firm.AccentColorHex,
            firm.CurrencyCode,
            firm.TaxLabel,
            firm.LogoAttachmentId);

        var year = today.Year;

        // Invoice 1: PAID (Meridian Biotech)
        var inv1Id = Guid.NewGuid();
        var inv1Line1Id = Guid.NewGuid();
        var inv1Line2Id = Guid.NewGuid();
        var inv1Te1Id = Guid.NewGuid();
        var inv1Exp1Id = Guid.NewGuid();
        var inv1Number = InvoiceNumbering.Format(firm.InvoicePrefix, year, 1);

        var inv1Te1 = new TimeEntry
        {
            Id = inv1Te1Id,
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            UserId = adminUser.Id,
            EntryDate = today.AddDays(-62),
            Description = "Drafted Series C board consent and reviewed investor side letters.",
            RawHours = 6.0m,
            RoundedHours = 6.0m,
            HourlyRate = 550m,
            Amount = 3300m,
            IsBillable = true,
            InvoiceLineId = inv1Line1Id,
            CreatedAt = now.AddDays(-62),
            UpdatedAt = now.AddDays(-60),
        };
        var inv1Exp1 = new Expense
        {
            Id = inv1Exp1Id,
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            UserId = billingUser.Id,
            ExpenseDate = today.AddDays(-61),
            Category = "Filing Fee",
            Description = "Delaware Secretary of State certified charter filing fee.",
            Amount = 425m,
            IsBillable = true,
            InvoiceLineId = inv1Line2Id,
            CreatedAt = now.AddDays(-61),
            UpdatedAt = now.AddDays(-60),
        };
        var inv1Lines = new List<InvoiceLine>
        {
            new()
            {
                Id = inv1Line1Id,
                FirmId = DemoFirmId,
                InvoiceId = inv1Id,
                LineType = InvoiceLineType.Time,
                SortOrder = 1,
                EntryDate = inv1Te1.EntryDate,
                Description = inv1Te1.Description,
                Quantity = inv1Te1.RoundedHours,
                UnitPrice = inv1Te1.HourlyRate,
                Amount = inv1Te1.Amount,
                SourceTimeEntryId = inv1Te1.Id,
                CreatedAt = now.AddDays(-60),
            },
            new()
            {
                Id = inv1Line2Id,
                FirmId = DemoFirmId,
                InvoiceId = inv1Id,
                LineType = InvoiceLineType.Expense,
                SortOrder = 2,
                EntryDate = inv1Exp1.ExpenseDate,
                Description = inv1Exp1.Description,
                Quantity = 1m,
                UnitPrice = inv1Exp1.Amount,
                Amount = inv1Exp1.Amount,
                SourceExpenseId = inv1Exp1.Id,
                CreatedAt = now.AddDays(-60),
            },
        };
        var inv1Totals = InvoiceCalculator.Calculate(inv1Lines.Select(l => l.Amount), 0m, firm.TaxPercent).Value!;
        var inv1 = new Invoice
        {
            Id = inv1Id,
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            ClientContactId = meridian.Id,
            InvoiceNumber = inv1Number,
            Status = InvoiceStatus.Paid,
            IssueDate = today.AddDays(-60),
            DueDate = today.AddDays(-30),
            CurrencyCode = firm.CurrencyCode,
            TaxLabel = firm.TaxLabel,
            TaxPercent = firm.TaxPercent,
            Subtotal = inv1Totals.Subtotal,
            DiscountAmount = inv1Totals.DiscountAmount,
            TaxableAmount = inv1Totals.TaxableAmount,
            TaxAmount = inv1Totals.TaxAmount,
            TotalAmount = inv1Totals.TotalAmount,
            Notes = "Thank you for your prompt payment.",
            PaymentInstructions = firm.PaymentInstructions,
            PublicToken = GeneratePublicToken(),
            FirmSnapshotJson = JsonSerializer.Serialize(firmSnapshot),
            ClientSnapshotJson = JsonSerializer.Serialize(ToClientSnapshot(meridian)),
            FinalizedAt = now.AddDays(-60),
            SentAt = now.AddDays(-60),
            CreatedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-60),
            UpdatedAt = now.AddDays(-42),
            Lines = inv1Lines,
        };

        // Invoice 2: SENT & OVERDUE (45 days past due — Horizon Logistics)
        var inv2Id = Guid.NewGuid();
        var inv2Line1Id = Guid.NewGuid();
        var inv2Line2Id = Guid.NewGuid();
        var inv2Te1Id = Guid.NewGuid();
        var inv2Exp1Id = Guid.NewGuid();
        var inv2Number = InvoiceNumbering.Format(firm.InvoicePrefix, year, 2);

        var inv2Te1 = new TimeEntry
        {
            Id = inv2Te1Id,
            FirmId = DemoFirmId,
            MatterId = matter2.Id,
            UserId = attorneyUser.Id,
            EntryDate = today.AddDays(-76),
            Description = "Prepared complaint, indemnity demand letter, and initial discovery requests.",
            RawHours = 10.0m,
            RoundedHours = 10.0m,
            HourlyRate = 450m,
            Amount = 4500m,
            IsBillable = true,
            InvoiceLineId = inv2Line1Id,
            CreatedAt = now.AddDays(-76),
            UpdatedAt = now.AddDays(-75),
        };
        var inv2Exp1 = new Expense
        {
            Id = inv2Exp1Id,
            FirmId = DemoFirmId,
            MatterId = matter2.Id,
            UserId = attorneyUser.Id,
            ExpenseDate = today.AddDays(-75),
            Category = "Court Filing",
            Description = "Northern District of California civil complaint filing fee.",
            Amount = 405m,
            IsBillable = true,
            InvoiceLineId = inv2Line2Id,
            CreatedAt = now.AddDays(-75),
            UpdatedAt = now.AddDays(-75),
        };
        var inv2Lines = new List<InvoiceLine>
        {
            new()
            {
                Id = inv2Line1Id,
                FirmId = DemoFirmId,
                InvoiceId = inv2Id,
                LineType = InvoiceLineType.Time,
                SortOrder = 1,
                EntryDate = inv2Te1.EntryDate,
                Description = inv2Te1.Description,
                Quantity = inv2Te1.RoundedHours,
                UnitPrice = inv2Te1.HourlyRate,
                Amount = inv2Te1.Amount,
                SourceTimeEntryId = inv2Te1.Id,
                CreatedAt = now.AddDays(-75),
            },
            new()
            {
                Id = inv2Line2Id,
                FirmId = DemoFirmId,
                InvoiceId = inv2Id,
                LineType = InvoiceLineType.Expense,
                SortOrder = 2,
                EntryDate = inv2Exp1.ExpenseDate,
                Description = inv2Exp1.Description,
                Quantity = 1m,
                UnitPrice = inv2Exp1.Amount,
                Amount = inv2Exp1.Amount,
                SourceExpenseId = inv2Exp1.Id,
                CreatedAt = now.AddDays(-75),
            },
        };
        var inv2Totals = InvoiceCalculator.Calculate(inv2Lines.Select(l => l.Amount), 0m, firm.TaxPercent).Value!;
        var inv2 = new Invoice
        {
            Id = inv2Id,
            FirmId = DemoFirmId,
            MatterId = matter2.Id,
            ClientContactId = horizon.Id,
            InvoiceNumber = inv2Number,
            Status = InvoiceStatus.Sent,
            IssueDate = today.AddDays(-75),
            DueDate = today.AddDays(-45),
            CurrencyCode = firm.CurrencyCode,
            TaxLabel = firm.TaxLabel,
            TaxPercent = firm.TaxPercent,
            Subtotal = inv2Totals.Subtotal,
            DiscountAmount = inv2Totals.DiscountAmount,
            TaxableAmount = inv2Totals.TaxableAmount,
            TaxAmount = inv2Totals.TaxAmount,
            TotalAmount = inv2Totals.TotalAmount,
            Notes = "Initial litigation pleading and filing costs.",
            PaymentInstructions = firm.PaymentInstructions,
            PublicToken = GeneratePublicToken(),
            FirmSnapshotJson = JsonSerializer.Serialize(firmSnapshot),
            ClientSnapshotJson = JsonSerializer.Serialize(ToClientSnapshot(horizon)),
            FinalizedAt = now.AddDays(-75),
            SentAt = now.AddDays(-74),
            CreatedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-75),
            UpdatedAt = now.AddDays(-74),
            Lines = inv2Lines,
        };

        // Invoice 3: PARTIALLY PAID (Clara Chen — Flat Fee)
        var inv3Id = Guid.NewGuid();
        var inv3Line1Id = Guid.NewGuid();
        var inv3Number = InvoiceNumbering.Format(firm.InvoicePrefix, year, 3);
        var inv3Lines = new List<InvoiceLine>
        {
            new()
            {
                Id = inv3Line1Id,
                FirmId = DemoFirmId,
                InvoiceId = inv3Id,
                LineType = InvoiceLineType.Manual,
                SortOrder = 1,
                EntryDate = today.AddDays(-25),
                Description = "Flat-fee executive employment agreement negotiation and redlines.",
                Quantity = 1m,
                UnitPrice = 4500m,
                Amount = 4500m,
                CreatedAt = now.AddDays(-25),
            },
        };
        var inv3Totals = InvoiceCalculator.Calculate(inv3Lines.Select(l => l.Amount), 0m, firm.TaxPercent).Value!;
        var inv3 = new Invoice
        {
            Id = inv3Id,
            FirmId = DemoFirmId,
            MatterId = matter3.Id,
            ClientContactId = claraChen.Id,
            InvoiceNumber = inv3Number,
            Status = InvoiceStatus.PartiallyPaid,
            IssueDate = today.AddDays(-25),
            DueDate = today.AddDays(5),
            CurrencyCode = firm.CurrencyCode,
            TaxLabel = firm.TaxLabel,
            TaxPercent = firm.TaxPercent,
            Subtotal = inv3Totals.Subtotal,
            DiscountAmount = inv3Totals.DiscountAmount,
            TaxableAmount = inv3Totals.TaxableAmount,
            TaxAmount = inv3Totals.TaxAmount,
            TotalAmount = inv3Totals.TotalAmount,
            Notes = "50% deposit applied; remaining balance due upon final execution.",
            PaymentInstructions = firm.PaymentInstructions,
            PublicToken = GeneratePublicToken(),
            FirmSnapshotJson = JsonSerializer.Serialize(firmSnapshot),
            ClientSnapshotJson = JsonSerializer.Serialize(ToClientSnapshot(claraChen)),
            FinalizedAt = now.AddDays(-25),
            SentAt = now.AddDays(-25),
            CreatedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-25),
            UpdatedAt = now.AddDays(-18),
            Lines = inv3Lines,
        };

        // Invoice 4: DRAFT (Meridian Biotech)
        var inv4Id = Guid.NewGuid();
        var inv4Line1Id = Guid.NewGuid();
        var inv4Te1Id = Guid.NewGuid();
        var inv4Te1 = new TimeEntry
        {
            Id = inv4Te1Id,
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            UserId = adminUser.Id,
            EntryDate = today.AddDays(-8),
            Description = "Reviewed EU clinical trial licensing addendum and indemnity cap.",
            RawHours = 3.5m,
            RoundedHours = 3.5m,
            HourlyRate = 550m,
            Amount = 1925m,
            IsBillable = true,
            InvoiceLineId = inv4Line1Id,
            CreatedAt = now.AddDays(-8),
            UpdatedAt = now.AddDays(-2),
        };
        var inv4Lines = new List<InvoiceLine>
        {
            new()
            {
                Id = inv4Line1Id,
                FirmId = DemoFirmId,
                InvoiceId = inv4Id,
                LineType = InvoiceLineType.Time,
                SortOrder = 1,
                EntryDate = inv4Te1.EntryDate,
                Description = inv4Te1.Description,
                Quantity = inv4Te1.RoundedHours,
                UnitPrice = inv4Te1.HourlyRate,
                Amount = inv4Te1.Amount,
                SourceTimeEntryId = inv4Te1.Id,
                CreatedAt = now.AddDays(-2),
            },
        };
        var inv4Totals = InvoiceCalculator.Calculate(inv4Lines.Select(l => l.Amount), 0m, firm.TaxPercent).Value!;
        var inv4 = new Invoice
        {
            Id = inv4Id,
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            ClientContactId = meridian.Id,
            Status = InvoiceStatus.Draft,
            IssueDate = today,
            DueDate = today.AddDays(30),
            CurrencyCode = firm.CurrencyCode,
            TaxLabel = firm.TaxLabel,
            TaxPercent = firm.TaxPercent,
            Subtotal = inv4Totals.Subtotal,
            DiscountAmount = inv4Totals.DiscountAmount,
            TaxableAmount = inv4Totals.TaxableAmount,
            TaxAmount = inv4Totals.TaxAmount,
            TotalAmount = inv4Totals.TotalAmount,
            Notes = "Draft monthly statement awaiting partner review.",
            PaymentInstructions = firm.PaymentInstructions,
            CreatedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddDays(-2),
            Lines = inv4Lines,
        };

        // Generate real PDF attachments for finalized invoices so /api/public/invoices/{token}/pdf works immediately
        var pdfAttachments = new List<Attachment>();
        foreach (var (inv, matter, client) in new[]
        {
            (inv1, matter1, meridian),
            (inv2, matter2, horizon),
            (inv3, matter3, claraChen),
        })
        {
            var pdfAttachment = await GenerateAndStorePdfAsync(inv, matter, firmSnapshot, ToClientSnapshot(client), billingUser.Id, now, ct);
            inv.PdfAttachmentId = pdfAttachment.Id;
            pdfAttachments.Add(pdfAttachment);
        }

        db.Attachments.AddRange(pdfAttachments);
        db.Invoices.AddRange(inv1, inv2, inv3, inv4);
        db.InvoiceCounters.Add(new InvoiceCounter
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            Year = year,
            LastSequence = 3,
            UpdatedAt = now,
        });

        // Unbilled WIP Time Entries & Expenses
        var wipTe1 = new TimeEntry
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            MatterId = matter2.Id,
            UserId = attorneyUser.Id,
            EntryDate = today.AddDays(-3),
            Description = "Deposition outline preparation for Apex Robotics operations director.",
            RawHours = 4.2m,
            RoundedHours = 4.2m,
            HourlyRate = 450m,
            Amount = 1890m,
            IsBillable = true,
            CreatedAt = now.AddDays(-3),
            UpdatedAt = now.AddDays(-3),
        };
        var wipTe2 = new TimeEntry
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            MatterId = matter1.Id,
            UserId = adminUser.Id,
            EntryDate = today.AddDays(-1),
            Description = "Strategy call with general counsel regarding Q1 patent licensing milestones.",
            RawHours = 1.8m,
            RoundedHours = 1.8m,
            HourlyRate = 550m,
            Amount = 990m,
            IsBillable = true,
            CreatedAt = now.AddDays(-1),
            UpdatedAt = now.AddDays(-1),
        };
        var wipExp1 = new Expense
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            MatterId = matter2.Id,
            UserId = staffUser.Id,
            ExpenseDate = today.AddDays(-2),
            Category = "Courier & Service",
            Description = "Expedited process server delivery for third-party subpoena.",
            Amount = 185m,
            IsBillable = true,
            CreatedAt = now.AddDays(-2),
            UpdatedAt = now.AddDays(-2),
        };

        db.TimeEntries.AddRange(inv1Te1, inv2Te1, inv4Te1, wipTe1, wipTe2);
        db.Expenses.AddRange(inv1Exp1, inv2Exp1, wipExp1);

        // 10. Payments & Allocations
        var pay1Id = Guid.NewGuid();
        var pay1 = new Payment
        {
            Id = pay1Id,
            FirmId = DemoFirmId,
            ClientContactId = meridian.Id,
            PaymentDate = today.AddDays(-42),
            Amount = inv1.TotalAmount,
            CurrencyCode = firm.CurrencyCode,
            Method = PaymentMethod.BankTransfer,
            Reference = "ACH-2026-88412",
            Notes = "Full settlement of invoice " + inv1Number,
            RecordedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-42),
            UpdatedAt = now.AddDays(-42),
            Allocations =
            [
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    FirmId = DemoFirmId,
                    PaymentId = pay1Id,
                    InvoiceId = inv1.Id,
                    Amount = inv1.TotalAmount,
                    AllocatedAt = now.AddDays(-42),
                    AllocatedByUserId = billingUser.Id,
                },
            ],
        };

        var pay2Id = Guid.NewGuid();
        var pay2 = new Payment
        {
            Id = pay2Id,
            FirmId = DemoFirmId,
            ClientContactId = claraChen.Id,
            PaymentDate = today.AddDays(-18),
            Amount = 2250m,
            CurrencyCode = firm.CurrencyCode,
            Method = PaymentMethod.Card,
            Reference = "CHK-4410",
            Notes = "50% initial engagement installment.",
            RecordedByUserId = billingUser.Id,
            CreatedAt = now.AddDays(-18),
            UpdatedAt = now.AddDays(-18),
            Allocations =
            [
                new PaymentAllocation
                {
                    Id = Guid.NewGuid(),
                    FirmId = DemoFirmId,
                    PaymentId = pay2Id,
                    InvoiceId = inv3.Id,
                    Amount = 2250m,
                    AllocatedAt = now.AddDays(-18),
                    AllocatedByUserId = billingUser.Id,
                },
            ],
        };
        db.Payments.AddRange(pay1, pay2);

        // 11. Demo Outbox Emails
        db.DemoEmailMessages.AddRange(
            new DemoEmailMessage
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                InvoiceId = inv2.Id,
                ToEmail = horizon.Email!,
                ToName = horizon.DisplayName,
                FromEmail = "billing@vanguardreyes.demo",
                FromName = DemoFirmName,
                Subject = $"Invoice {inv2Number} from {DemoFirmName} — ${inv2.TotalAmount:N2} due {inv2.DueDate:yyyy-MM-dd}",
                HtmlBody = $"<p>Dear {horizon.DisplayName},</p><p>Please find attached invoice <strong>{inv2Number}</strong> for <strong>${inv2.TotalAmount:N2}</strong>.</p><p>View online: <code>/i/{inv2.PublicToken}</code></p>",
                TextBody = $"Invoice {inv2Number} for ${inv2.TotalAmount:N2}. View online at /i/{inv2.PublicToken}",
                RelatedEntityType = "Invoice",
                RelatedEntityId = inv2.Id,
                CreatedAt = now.AddDays(-74),
            },
            new DemoEmailMessage
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                InvoiceId = inv3.Id,
                ToEmail = claraChen.Email!,
                ToName = claraChen.DisplayName,
                FromEmail = "billing@vanguardreyes.demo",
                FromName = DemoFirmName,
                Subject = $"Invoice {inv3Number} from {DemoFirmName} — ${inv3.TotalAmount:N2} due {inv3.DueDate:yyyy-MM-dd}",
                HtmlBody = $"<p>Dear {claraChen.DisplayName},</p><p>Please find attached invoice <strong>{inv3Number}</strong> for <strong>${inv3.TotalAmount:N2}</strong>.</p><p>View online: <code>/i/{inv3.PublicToken}</code></p>",
                TextBody = $"Invoice {inv3Number} for ${inv3.TotalAmount:N2}. View online at /i/{inv3.PublicToken}",
                RelatedEntityType = "Invoice",
                RelatedEntityId = inv3.Id,
                CreatedAt = now.AddDays(-25),
            });

        // 12. Audit Entries
        db.AuditEntries.AddRange(
            new AuditEntry
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                ActorUserId = billingUser.Id,
                ActorRole = AuthPolicies.Billing,
                Action = "invoice.finalized",
                EntityType = "Invoice",
                EntityId = inv2.Id,
                MetadataJson = JsonSerializer.Serialize(new { invoiceNumber = inv2Number, totalAmount = inv2.TotalAmount }),
                OccurredAt = now.AddDays(-75),
            },
            new AuditEntry
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                ActorUserId = billingUser.Id,
                ActorRole = AuthPolicies.Billing,
                Action = "payment.recorded",
                EntityType = "Payment",
                EntityId = pay1.Id,
                MetadataJson = JsonSerializer.Serialize(new { amount = pay1.Amount, invoiceNumber = inv1Number }),
                OccurredAt = now.AddDays(-42),
            },
            new AuditEntry
            {
                Id = Guid.NewGuid(),
                FirmId = DemoFirmId,
                ActorUserId = adminUser.Id,
                ActorRole = AuthPolicies.FirmAdmin,
                Action = "demo.seeded",
                EntityType = "Firm",
                EntityId = DemoFirmId,
                MetadataJson = JsonSerializer.Serialize(new { firmName = DemoFirmName }),
                OccurredAt = now,
            });

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private async Task<AppUser> CreateDemoUserAsync(string email, string fullName, string role, DateTimeOffset createdAt)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            FirmId = DemoFirmId,
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            Role = role,
            IsActive = true,
            CreatedAt = createdAt,
        };

        var result = await userManager.CreateAsync(user, DemoPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Failed to create demo user {email}: {errors}");
        }

        return user;
    }

    private async Task<Attachment> GenerateAndStorePdfAsync(
        Invoice invoice,
        Matter matter,
        FirmInvoiceSnapshot firmSnapshot,
        ClientInvoiceSnapshot clientSnapshot,
        Guid uploadedByUserId,
        DateTimeOffset now,
        CancellationToken ct)
    {
        var pdfModel = new InvoicePdfModel(
            InvoiceNumber: invoice.InvoiceNumber!,
            Status: invoice.Status.ToString(),
            IssueDate: invoice.IssueDate,
            DueDate: invoice.DueDate,
            MatterCode: matter.Code,
            MatterTitle: matter.Title,
            Firm: firmSnapshot,
            Client: clientSnapshot,
            FirmLogoBytes: null,
            Subtotal: invoice.Subtotal,
            DiscountAmount: invoice.DiscountAmount,
            TaxableAmount: invoice.TaxableAmount,
            TaxPercent: invoice.TaxPercent,
            TaxAmount: invoice.TaxAmount,
            TotalAmount: invoice.TotalAmount,
            Notes: invoice.Notes,
            PaymentInstructions: invoice.PaymentInstructions,
            Lines: invoice.Lines
                .OrderBy(l => l.SortOrder)
                .Select(l => new InvoicePdfLineItem(
                    l.EntryDate,
                    l.LineType.ToString(),
                    l.Description,
                    l.Quantity,
                    l.UnitPrice,
                    l.Amount))
                .ToList());

        var pdfBytes = pdfGenerator.Generate(pdfModel);
        var attachmentId = Guid.NewGuid();
        var storageKey = $"{DemoFirmId}/invoices/{invoice.Id}/{attachmentId:N}.pdf";

        await using var stream = new MemoryStream(pdfBytes);
        await fileStorage.SaveAsync(storageKey, stream, "application/pdf", ct);

        return new Attachment
        {
            Id = attachmentId,
            FirmId = DemoFirmId,
            UploadedByUserId = uploadedByUserId,
            FileName = $"{invoice.InvoiceNumber}.pdf",
            ContentType = "application/pdf",
            SizeBytes = pdfBytes.Length,
            StorageKey = storageKey,
            CreatedAt = now,
        };
    }

    private static ClientInvoiceSnapshot ToClientSnapshot(Contact contact) => new(
        contact.DisplayName,
        contact.Email,
        contact.Phone,
        contact.Address);

    private static string GeneratePublicToken() =>
        WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
}
