using System.Globalization;
using LexBill.Api.Common.Auth;
using LexBill.Api.Common.Tenancy;
using LexBill.Api.Common.Time;
using LexBill.Api.Domain.Billing;
using LexBill.Api.Persistence;
using LexBill.Api.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace LexBill.Api.Features.Reports;

public static class ReportEndpoints
{
    private static readonly InvoiceStatus[] OpenArStatuses =
    [
        InvoiceStatus.Finalized,
        InvoiceStatus.Sent,
        InvoiceStatus.PartiallyPaid,
    ];

    private static readonly InvoiceStatus[] BilledStatuses =
    [
        InvoiceStatus.Finalized,
        InvoiceStatus.Sent,
        InvoiceStatus.PartiallyPaid,
        InvoiceStatus.Paid,
    ];

    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/reports")
            .WithTags("Reports")
            .RequireAuthorization(AuthPolicies.ReportsAccess);

        group.MapGet("/dashboard", GetDashboardAsync);
        group.MapGet("/wip", GetWipReportAsync);
        group.MapGet("/ar-aging", GetArAgingReportAsync);
        group.MapGet("/billed-vs-collected", GetBilledVsCollectedReportAsync);
        group.MapGet("/lead-funnel", GetLeadFunnelReportAsync);

        return app;
    }

    private static bool IsAttorneyScope(ITenantContext tenantContext) =>
        string.Equals(tenantContext.Role, AuthPolicies.Attorney, StringComparison.OrdinalIgnoreCase);

    private static async Task<string> GetFirmCurrencyAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var firmId = tenantContext.RequireFirmId();
        var currency = await db.Firms
            .AsNoTracking()
            .Where(f => f.Id == firmId)
            .Select(f => f.CurrencyCode)
            .FirstOrDefaultAsync(ct);

        return string.IsNullOrWhiteSpace(currency) ? "USD" : currency;
    }

    private static async Task<IResult> GetDashboardAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var isAttorney = IsAttorneyScope(tenantContext);
        var userId = tenantContext.RequireUserId();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var currencyCode = await GetFirmCurrencyAsync(db, tenantContext, ct);

        // 1. Unbilled WIP (billable, uninvoiced, non-running time entries + billable uninvoiced expenses)
        var timeQuery = db.TimeEntries
            .AsNoTracking()
            .Where(t => t.IsBillable && t.InvoiceLineId == null && !(t.TimerStartedAt != null && t.TimerStoppedAt == null));

        var expenseQuery = db.Expenses
            .AsNoTracking()
            .Where(e => e.IsBillable && e.InvoiceLineId == null);

        if (isAttorney)
        {
            timeQuery = timeQuery.Where(t => t.Matter!.ResponsibleAttorneyId == userId);
            expenseQuery = expenseQuery.Where(e => e.Matter!.ResponsibleAttorneyId == userId);
        }

        var unbilledTime = await timeQuery.SumAsync(t => (decimal?)t.Amount, ct) ?? 0m;
        var unbilledExpenses = await expenseQuery.SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;
        var unbilledWipTotal = Money.RoundCurrency(unbilledTime + unbilledExpenses);

        // 2. Outstanding A/R
        var openInvoicesQuery = db.Invoices
            .AsNoTracking()
            .Where(i => OpenArStatuses.Contains(i.Status));

        if (isAttorney)
        {
            openInvoicesQuery = openInvoicesQuery.Where(i => i.Matter!.ResponsibleAttorneyId == userId);
        }

        var openInvoices = await openInvoicesQuery
            .Select(i => new { i.Id, i.TotalAmount })
            .ToListAsync(ct);

        decimal outstandingArTotal = 0m;
        if (openInvoices.Count > 0)
        {
            var openIds = openInvoices.Select(i => i.Id).ToList();
            var allocatedMap = await db.PaymentAllocations
                .AsNoTracking()
                .Where(a => openIds.Contains(a.InvoiceId) && a.ReversedAt == null)
                .GroupBy(a => a.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Paid = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Paid, ct);

            outstandingArTotal = Money.RoundCurrency(openInvoices.Sum(inv =>
                Math.Max(0m, inv.TotalAmount - allocatedMap.GetValueOrDefault(inv.Id, 0m))));
        }

        // 3. Collected MTD (non-reversed allocations whose Payment.PaymentDate is in current month)
        var collectedQuery = db.PaymentAllocations
            .AsNoTracking()
            .Where(a => a.ReversedAt == null
                && a.Payment!.PaymentDate >= monthStart
                && a.Payment.PaymentDate <= today);

        if (isAttorney)
        {
            collectedQuery = collectedQuery.Where(a => a.Invoice!.Matter!.ResponsibleAttorneyId == userId);
        }

        var collectedMtd = Money.RoundCurrency(await collectedQuery.SumAsync(a => (decimal?)a.Amount, ct) ?? 0m);

        // 4. Active Matters
        var mattersQuery = db.Matters
            .AsNoTracking()
            .Where(m => m.Status == MatterStatus.Open);

        if (isAttorney)
        {
            mattersQuery = mattersQuery.Where(m => m.ResponsibleAttorneyId == userId);
        }

        var activeMatters = await mattersQuery.CountAsync(ct);

        // 5. Active Leads
        var leadsQuery = db.Leads
            .AsNoTracking()
            .Where(l => !l.LeadStage!.IsWon && !l.LeadStage.IsLost);

        if (isAttorney)
        {
            leadsQuery = leadsQuery.Where(l => l.AssignedAttorneyId == userId);
        }

        var activeLeads = await leadsQuery.CountAsync(ct);

        return Results.Ok(new DashboardKpisDto(
            UnbilledWipTotal: unbilledWipTotal,
            OutstandingArTotal: outstandingArTotal,
            CollectedMtd: collectedMtd,
            ActiveMatters: activeMatters,
            ActiveLeads: activeLeads,
            CurrencyCode: currencyCode,
            IsScopedToAttorney: isAttorney,
            AsOfDate: today));
    }

    private static async Task<IResult> GetWipReportAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var isAttorney = IsAttorneyScope(tenantContext);
        var userId = tenantContext.RequireUserId();
        var currencyCode = await GetFirmCurrencyAsync(db, tenantContext, ct);

        var timeQuery = db.TimeEntries
            .AsNoTracking()
            .Where(t => t.IsBillable && t.InvoiceLineId == null && !(t.TimerStartedAt != null && t.TimerStoppedAt == null));

        var expenseQuery = db.Expenses
            .AsNoTracking()
            .Where(e => e.IsBillable && e.InvoiceLineId == null);

        if (isAttorney)
        {
            timeQuery = timeQuery.Where(t => t.Matter!.ResponsibleAttorneyId == userId);
            expenseQuery = expenseQuery.Where(e => e.Matter!.ResponsibleAttorneyId == userId);
        }

        var timeRows = await timeQuery
            .Select(t => new
            {
                t.MatterId,
                MatterCode = t.Matter!.Code,
                MatterTitle = t.Matter.Title,
                ClientName = t.Matter.ClientContact != null ? t.Matter.ClientContact.DisplayName : null,
                ResponsibleAttorneyName = t.Matter.ResponsibleAttorney != null ? t.Matter.ResponsibleAttorney.FullName : null,
                t.UserId,
                UserName = t.User != null ? t.User.FullName : "Unknown",
                t.RoundedHours,
                t.Amount,
            })
            .ToListAsync(ct);

        var expenseRows = await expenseQuery
            .Select(e => new
            {
                e.MatterId,
                MatterCode = e.Matter!.Code,
                MatterTitle = e.Matter.Title,
                ClientName = e.Matter.ClientContact != null ? e.Matter.ClientContact.DisplayName : null,
                ResponsibleAttorneyName = e.Matter.ResponsibleAttorney != null ? e.Matter.ResponsibleAttorney.FullName : null,
                e.UserId,
                UserName = e.User != null ? e.User.FullName : "Unknown",
                e.Amount,
            })
            .ToListAsync(ct);

        // Group by Matter
        var matterMap = new Dictionary<Guid, (string Code, string Title, string? Client, string? Attorney, decimal Hours, decimal TimeAmt, decimal ExpAmt)>();

        foreach (var t in timeRows)
        {
            if (matterMap.TryGetValue(t.MatterId, out var acc))
            {
                matterMap[t.MatterId] = (acc.Code, acc.Title, acc.Client, acc.Attorney, acc.Hours + t.RoundedHours, acc.TimeAmt + t.Amount, acc.ExpAmt);
            }
            else
            {
                matterMap[t.MatterId] = (t.MatterCode, t.MatterTitle, t.ClientName, t.ResponsibleAttorneyName, t.RoundedHours, t.Amount, 0m);
            }
        }

        foreach (var e in expenseRows)
        {
            if (matterMap.TryGetValue(e.MatterId, out var acc))
            {
                matterMap[e.MatterId] = (acc.Code, acc.Title, acc.Client, acc.Attorney, acc.Hours, acc.TimeAmt, acc.ExpAmt + e.Amount);
            }
            else
            {
                matterMap[e.MatterId] = (e.MatterCode, e.MatterTitle, e.ClientName, e.ResponsibleAttorneyName, 0m, 0m, e.Amount);
            }
        }

        var byMatter = matterMap
            .Select(kvp =>
            {
                var v = kvp.Value;
                var timeAmt = Money.RoundCurrency(v.TimeAmt);
                var expAmt = Money.RoundCurrency(v.ExpAmt);
                return new WipByMatterDto(
                    kvp.Key,
                    v.Code,
                    v.Title,
                    v.Client,
                    v.Attorney,
                    Math.Round(v.Hours, 2, MidpointRounding.AwayFromZero),
                    timeAmt,
                    expAmt,
                    Money.RoundCurrency(timeAmt + expAmt));
            })
            .OrderByDescending(x => x.TotalWip)
            .ThenBy(x => x.MatterCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        // Group by Attorney (timekeeper / expense owner)
        var attorneyMap = new Dictionary<Guid, (string Name, decimal Hours, decimal TimeAmt, decimal ExpAmt)>();

        foreach (var t in timeRows)
        {
            if (attorneyMap.TryGetValue(t.UserId, out var acc))
            {
                attorneyMap[t.UserId] = (acc.Name, acc.Hours + t.RoundedHours, acc.TimeAmt + t.Amount, acc.ExpAmt);
            }
            else
            {
                attorneyMap[t.UserId] = (t.UserName, t.RoundedHours, t.Amount, 0m);
            }
        }

        foreach (var e in expenseRows)
        {
            if (attorneyMap.TryGetValue(e.UserId, out var acc))
            {
                attorneyMap[e.UserId] = (acc.Name, acc.Hours, acc.TimeAmt, acc.ExpAmt + e.Amount);
            }
            else
            {
                attorneyMap[e.UserId] = (e.UserName, 0m, 0m, e.Amount);
            }
        }

        var byAttorney = attorneyMap
            .Select(kvp =>
            {
                var v = kvp.Value;
                var timeAmt = Money.RoundCurrency(v.TimeAmt);
                var expAmt = Money.RoundCurrency(v.ExpAmt);
                return new WipByAttorneyDto(
                    kvp.Key,
                    v.Name,
                    Math.Round(v.Hours, 2, MidpointRounding.AwayFromZero),
                    timeAmt,
                    expAmt,
                    Money.RoundCurrency(timeAmt + expAmt));
            })
            .OrderByDescending(x => x.TotalWip)
            .ThenBy(x => x.AttorneyName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var totalHours = Math.Round(byMatter.Sum(x => x.TimeHours), 2, MidpointRounding.AwayFromZero);
        var totalTimeAmt = Money.RoundCurrency(byMatter.Sum(x => x.TimeAmount));
        var totalExpAmt = Money.RoundCurrency(byMatter.Sum(x => x.ExpenseAmount));
        var grandTotal = Money.RoundCurrency(totalTimeAmt + totalExpAmt);

        return Results.Ok(new WipReportDto(
            CurrencyCode: currencyCode,
            IsScopedToAttorney: isAttorney,
            TotalTimeHours: totalHours,
            TotalTimeAmount: totalTimeAmt,
            TotalExpenseAmount: totalExpAmt,
            GrandTotal: grandTotal,
            ByMatter: byMatter,
            ByAttorney: byAttorney));
    }

    private static async Task<IResult> GetArAgingReportAsync(
        DateOnly? asOf,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var isAttorney = IsAttorneyScope(tenantContext);
        var userId = tenantContext.RequireUserId();
        var asOfDate = asOf ?? DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var currencyCode = await GetFirmCurrencyAsync(db, tenantContext, ct);

        var query = db.Invoices
            .AsNoTracking()
            .Where(i => OpenArStatuses.Contains(i.Status));

        if (isAttorney)
        {
            query = query.Where(i => i.Matter!.ResponsibleAttorneyId == userId);
        }

        var openInvoices = await query
            .Select(i => new
            {
                i.Id,
                i.InvoiceNumber,
                i.MatterId,
                MatterCode = i.Matter != null ? i.Matter.Code : null,
                MatterTitle = i.Matter != null ? i.Matter.Title : null,
                i.ClientContactId,
                ClientName = i.ClientContact != null ? i.ClientContact.DisplayName : null,
                i.IssueDate,
                i.DueDate,
                i.TotalAmount,
            })
            .ToListAsync(ct);

        Dictionary<Guid, decimal> allocatedMap;
        if (openInvoices.Count > 0)
        {
            var ids = openInvoices.Select(i => i.Id).ToList();
            allocatedMap = await db.PaymentAllocations
                .AsNoTracking()
                .Where(a => ids.Contains(a.InvoiceId) && a.ReversedAt == null)
                .GroupBy(a => a.InvoiceId)
                .Select(g => new { InvoiceId = g.Key, Paid = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.InvoiceId, x => x.Paid, ct);
        }
        else
        {
            allocatedMap = new Dictionary<Guid, decimal>();
        }

        var agingItems = new List<AgingInvoiceItem>();
        var rows = new List<ArAgingInvoiceRowDto>();

        foreach (var inv in openInvoices)
        {
            var paid = Money.RoundCurrency(allocatedMap.GetValueOrDefault(inv.Id, 0m));
            var balance = Money.RoundCurrency(Math.Max(0m, inv.TotalAmount - paid));
            if (balance <= 0m)
            {
                continue;
            }

            var daysPastDue = Math.Max(0, asOfDate.DayNumber - inv.DueDate.DayNumber);
            var bucket = AgingBuckets.Classify(inv.DueDate, asOfDate);

            agingItems.Add(new AgingInvoiceItem(inv.Id, inv.DueDate, balance));
            rows.Add(new ArAgingInvoiceRowDto(
                inv.Id,
                inv.InvoiceNumber,
                inv.MatterId,
                inv.MatterCode,
                inv.MatterTitle,
                inv.ClientContactId,
                inv.ClientName,
                inv.IssueDate,
                inv.DueDate,
                daysPastDue,
                bucket.ToString(),
                inv.TotalAmount,
                paid,
                balance));
        }

        var summary = AgingBuckets.Summarize(agingItems, asOfDate);
        var orderedRows = rows
            .OrderByDescending(r => r.DaysPastDue)
            .ThenBy(r => r.DueDate)
            .ToList();

        return Results.Ok(new ArAgingReportDto(
            AsOfDate: asOfDate,
            CurrencyCode: currencyCode,
            IsScopedToAttorney: isAttorney,
            Summary: new ArAgingSummaryDto(
                summary.Current,
                summary.Days1To30,
                summary.Days31To60,
                summary.Days61To90,
                summary.Days90Plus,
                summary.Total),
            Invoices: orderedRows));
    }

    private static async Task<IResult> GetBilledVsCollectedReportAsync(
        int? months,
        AppDbContext db,
        ITenantContext tenantContext,
        IClock clock,
        CancellationToken ct)
    {
        var monthCount = months is >= 1 and <= 24 ? months.Value : 6;
        var isAttorney = IsAttorneyScope(tenantContext);
        var userId = tenantContext.RequireUserId();
        var today = DateOnly.FromDateTime(clock.UtcNow.UtcDateTime);
        var currencyCode = await GetFirmCurrencyAsync(db, tenantContext, ct);

        var currentMonthStart = new DateOnly(today.Year, today.Month, 1);
        var windowStart = currentMonthStart.AddMonths(-(monthCount - 1));
        var windowEnd = currentMonthStart.AddMonths(1).AddDays(-1);

        var billedQuery = db.Invoices
            .AsNoTracking()
            .Where(i => BilledStatuses.Contains(i.Status)
                && i.IssueDate >= windowStart
                && i.IssueDate <= windowEnd);

        var collectedQuery = db.PaymentAllocations
            .AsNoTracking()
            .Where(a => a.ReversedAt == null
                && a.Payment!.PaymentDate >= windowStart
                && a.Payment.PaymentDate <= windowEnd);

        if (isAttorney)
        {
            billedQuery = billedQuery.Where(i => i.Matter!.ResponsibleAttorneyId == userId);
            collectedQuery = collectedQuery.Where(a => a.Invoice!.Matter!.ResponsibleAttorneyId == userId);
        }

        var billedRows = await billedQuery
            .Select(i => new { i.IssueDate.Year, i.IssueDate.Month, i.TotalAmount })
            .ToListAsync(ct);

        var collectedRows = await collectedQuery
            .Select(a => new { a.Payment!.PaymentDate.Year, a.Payment.PaymentDate.Month, a.Amount })
            .ToListAsync(ct);

        var billedByMonth = billedRows
            .GroupBy(x => (x.Year, x.Month))
            .ToDictionary(g => g.Key, g => Money.RoundCurrency(g.Sum(x => x.TotalAmount)));

        var collectedByMonth = collectedRows
            .GroupBy(x => (x.Year, x.Month))
            .ToDictionary(g => g.Key, g => Money.RoundCurrency(g.Sum(x => x.Amount)));

        var series = new List<BilledVsCollectedPointDto>(monthCount);
        for (var i = 0; i < monthCount; i++)
        {
            var m = windowStart.AddMonths(i);
            var key = (m.Year, m.Month);
            var billed = billedByMonth.GetValueOrDefault(key, 0m);
            var collected = collectedByMonth.GetValueOrDefault(key, 0m);
            series.Add(new BilledVsCollectedPointDto(
                MonthKey: $"{m.Year:D4}-{m.Month:D2}",
                Label: m.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                Billed: billed,
                Collected: collected));
        }

        var totalBilled = Money.RoundCurrency(series.Sum(p => p.Billed));
        var totalCollected = Money.RoundCurrency(series.Sum(p => p.Collected));
        var collectionRate = totalBilled > 0m
            ? Math.Round((totalCollected / totalBilled) * 100m, 1, MidpointRounding.AwayFromZero)
            : 0m;

        return Results.Ok(new BilledVsCollectedReportDto(
            Months: monthCount,
            CurrencyCode: currencyCode,
            IsScopedToAttorney: isAttorney,
            TotalBilled: totalBilled,
            TotalCollected: totalCollected,
            CollectionRatePercent: collectionRate,
            Series: series));
    }

    private static async Task<IResult> GetLeadFunnelReportAsync(
        AppDbContext db,
        ITenantContext tenantContext,
        CancellationToken ct)
    {
        var isAttorney = IsAttorneyScope(tenantContext);
        var userId = tenantContext.RequireUserId();
        var currencyCode = await GetFirmCurrencyAsync(db, tenantContext, ct);

        var stages = await db.LeadStages
            .AsNoTracking()
            .OrderBy(s => s.SortOrder)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

        var leadsQuery = db.Leads.AsNoTracking();
        if (isAttorney)
        {
            leadsQuery = leadsQuery.Where(l => l.AssignedAttorneyId == userId);
        }

        var leadStats = await leadsQuery
            .GroupBy(l => l.LeadStageId)
            .Select(g => new
            {
                StageId = g.Key,
                Count = g.Count(),
                EstimatedValue = g.Sum(x => x.EstimatedValue ?? 0m),
            })
            .ToDictionaryAsync(x => x.StageId, ct);

        var stageDtos = stages
            .Select(s =>
            {
                var hasStats = leadStats.TryGetValue(s.Id, out var stat);
                return new LeadFunnelStageDto(
                    s.Id,
                    s.Name,
                    s.SortOrder,
                    s.IsWon,
                    s.IsLost,
                    hasStats ? stat!.Count : 0,
                    Money.RoundCurrency(hasStats ? stat!.EstimatedValue : 0m));
            })
            .ToList();

        var totalLeads = stageDtos.Sum(s => s.LeadCount);
        var wonLeads = stageDtos.Where(s => s.IsWon).Sum(s => s.LeadCount);
        var lostLeads = stageDtos.Where(s => s.IsLost).Sum(s => s.LeadCount);
        var activeLeads = stageDtos.Where(s => !s.IsWon && !s.IsLost).Sum(s => s.LeadCount);
        var totalEstimatedValue = Money.RoundCurrency(stageDtos.Sum(s => s.EstimatedValue));

        return Results.Ok(new LeadFunnelReportDto(
            CurrencyCode: currencyCode,
            IsScopedToAttorney: isAttorney,
            TotalLeads: totalLeads,
            ActiveLeads: activeLeads,
            WonLeads: wonLeads,
            LostLeads: lostLeads,
            TotalEstimatedValue: totalEstimatedValue,
            Stages: stageDtos));
    }
}
