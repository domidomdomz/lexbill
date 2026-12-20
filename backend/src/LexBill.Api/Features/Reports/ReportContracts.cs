namespace LexBill.Api.Features.Reports;

public sealed record DashboardKpisDto(
    decimal UnbilledWipTotal,
    decimal OutstandingArTotal,
    decimal CollectedMtd,
    int ActiveMatters,
    int ActiveLeads,
    string CurrencyCode,
    bool IsScopedToAttorney,
    DateOnly AsOfDate);

public sealed record WipByMatterDto(
    Guid MatterId,
    string MatterCode,
    string MatterTitle,
    string? ClientName,
    string? ResponsibleAttorneyName,
    decimal TimeHours,
    decimal TimeAmount,
    decimal ExpenseAmount,
    decimal TotalWip);

public sealed record WipByAttorneyDto(
    Guid UserId,
    string AttorneyName,
    decimal TimeHours,
    decimal TimeAmount,
    decimal ExpenseAmount,
    decimal TotalWip);

public sealed record WipReportDto(
    string CurrencyCode,
    bool IsScopedToAttorney,
    decimal TotalTimeHours,
    decimal TotalTimeAmount,
    decimal TotalExpenseAmount,
    decimal GrandTotal,
    IReadOnlyList<WipByMatterDto> ByMatter,
    IReadOnlyList<WipByAttorneyDto> ByAttorney);

public sealed record ArAgingSummaryDto(
    decimal Current,
    decimal Days1To30,
    decimal Days31To60,
    decimal Days61To90,
    decimal Days90Plus,
    decimal Total);

public sealed record ArAgingInvoiceRowDto(
    Guid InvoiceId,
    string? InvoiceNumber,
    Guid MatterId,
    string? MatterCode,
    string? MatterTitle,
    Guid ClientContactId,
    string? ClientName,
    DateOnly IssueDate,
    DateOnly DueDate,
    int DaysPastDue,
    string Bucket,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal BalanceDue);

public sealed record ArAgingReportDto(
    DateOnly AsOfDate,
    string CurrencyCode,
    bool IsScopedToAttorney,
    ArAgingSummaryDto Summary,
    IReadOnlyList<ArAgingInvoiceRowDto> Invoices);

public sealed record BilledVsCollectedPointDto(
    string MonthKey,
    string Label,
    decimal Billed,
    decimal Collected);

public sealed record BilledVsCollectedReportDto(
    int Months,
    string CurrencyCode,
    bool IsScopedToAttorney,
    decimal TotalBilled,
    decimal TotalCollected,
    decimal CollectionRatePercent,
    IReadOnlyList<BilledVsCollectedPointDto> Series);

public sealed record LeadFunnelStageDto(
    Guid StageId,
    string StageName,
    int SortOrder,
    bool IsWon,
    bool IsLost,
    int LeadCount,
    decimal EstimatedValue);

public sealed record LeadFunnelReportDto(
    string CurrencyCode,
    bool IsScopedToAttorney,
    int TotalLeads,
    int ActiveLeads,
    int WonLeads,
    int LostLeads,
    decimal TotalEstimatedValue,
    IReadOnlyList<LeadFunnelStageDto> Stages);
