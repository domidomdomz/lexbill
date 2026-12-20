using System.Globalization;
using System.Text.RegularExpressions;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LexBill.Api.Common.Pdf;

public sealed partial class QuestPdfInvoiceGenerator : IInvoicePdfGenerator
{
    private const string DefaultAccentColor = "#1E3A5F";

    static QuestPdfInvoiceGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(InvoicePdfModel model)
    {
        var accentHex = IsValidHexColor(model.Firm.AccentColorHex)
            ? model.Firm.AccentColorHex
            : DefaultAccentColor;

        var currency = string.IsNullOrWhiteSpace(model.Firm.CurrencyCode)
            ? "USD"
            : model.Firm.CurrencyCode.Trim().ToUpperInvariant();

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.Letter);
                page.Margin(40);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Element(c => ComposeHeader(c, model, accentHex));
                page.Content().PaddingVertical(18).Element(c => ComposeContent(c, model, accentHex, currency));
                page.Footer().Element(ComposeFooter);
            });
        }).GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, InvoicePdfModel model, string accentHex)
    {
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(left =>
                {
                    if (model.FirmLogoBytes is { Length: > 0 })
                    {
                        left.Item().MaxHeight(48).MaxWidth(160).Image(model.FirmLogoBytes).FitArea();
                        left.Item().PaddingTop(6);
                    }

                    left.Item().Text(model.Firm.Name)
                        .FontSize(18)
                        .Bold()
                        .FontColor(accentHex);

                    if (!string.IsNullOrWhiteSpace(model.Firm.Address))
                    {
                        left.Item().PaddingTop(2).Text(model.Firm.Address).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }

                    if (!string.IsNullOrWhiteSpace(model.Firm.TaxId))
                    {
                        left.Item().PaddingTop(2).Text($"Tax ID: {model.Firm.TaxId}").FontSize(9).FontColor(Colors.Grey.Darken2);
                    }
                });

                row.ConstantItem(200).AlignRight().Column(right =>
                {
                    right.Item().AlignRight().Text("INVOICE")
                        .FontSize(22)
                        .Bold()
                        .FontColor(accentHex);

                    right.Item().PaddingTop(4).AlignRight().Text(model.InvoiceNumber)
                        .FontSize(12)
                        .SemiBold();

                    right.Item().PaddingTop(6).AlignRight().Text($"Issue Date: {model.IssueDate:yyyy-MM-dd}").FontSize(9);
                    right.Item().AlignRight().Text($"Due Date: {model.DueDate:yyyy-MM-dd}").FontSize(9);
                    right.Item().AlignRight().Text($"Status: {model.Status}").FontSize(9).SemiBold();
                });
            });

            col.Item().PaddingTop(12).LineHorizontal(2).LineColor(accentHex);
        });
    }

    private static void ComposeContent(IContainer container, InvoicePdfModel model, string accentHex, string currency)
    {
        container.Column(col =>
        {
            col.Spacing(16);

            // Bill To & Matter Info
            col.Item().Row(row =>
            {
                row.RelativeItem().Column(billTo =>
                {
                    billTo.Item().Text("BILL TO").FontSize(8).Bold().FontColor(accentHex);
                    billTo.Item().PaddingTop(3).Text(model.Client.DisplayName).FontSize(11).SemiBold();
                    if (!string.IsNullOrWhiteSpace(model.Client.Email))
                    {
                        billTo.Item().Text(model.Client.Email).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }

                    if (!string.IsNullOrWhiteSpace(model.Client.Address))
                    {
                        billTo.Item().Text(model.Client.Address).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }
                });

                row.RelativeItem().Column(matterCol =>
                {
                    matterCol.Item().Text("MATTER").FontSize(8).Bold().FontColor(accentHex);
                    if (!string.IsNullOrWhiteSpace(model.MatterCode))
                    {
                        matterCol.Item().PaddingTop(3).Text(model.MatterCode).FontSize(10).SemiBold();
                    }

                    if (!string.IsNullOrWhiteSpace(model.MatterTitle))
                    {
                        matterCol.Item().Text(model.MatterTitle).FontSize(9).FontColor(Colors.Grey.Darken2);
                    }
                });
            });

            // Line Items Table
            col.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(72);   // Date
                    columns.RelativeColumn(4);    // Description
                    columns.ConstantColumn(55);   // Qty
                    columns.ConstantColumn(80);   // Rate
                    columns.ConstantColumn(85);   // Amount
                });

                table.Header(header =>
                {
                    header.Cell().Background(accentHex).Padding(6).Text("Date").FontColor(Colors.White).SemiBold().FontSize(9);
                    header.Cell().Background(accentHex).Padding(6).Text("Description").FontColor(Colors.White).SemiBold().FontSize(9);
                    header.Cell().Background(accentHex).Padding(6).AlignRight().Text("Qty").FontColor(Colors.White).SemiBold().FontSize(9);
                    header.Cell().Background(accentHex).Padding(6).AlignRight().Text("Rate").FontColor(Colors.White).SemiBold().FontSize(9);
                    header.Cell().Background(accentHex).Padding(6).AlignRight().Text("Amount").FontColor(Colors.White).SemiBold().FontSize(9);
                });

                foreach (var line in model.Lines)
                {
                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6)
                        .Text(line.EntryDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "—").FontSize(9);

                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6)
                        .Text(line.Description).FontSize(9);

                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                        .Text(line.Quantity.ToString("0.##", CultureInfo.InvariantCulture)).FontSize(9);

                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                        .Text(FormatMoney(line.UnitPrice, currency)).FontSize(9);

                    table.Cell().BorderBottom(0.5f).BorderColor(Colors.Grey.Lighten2).Padding(6).AlignRight()
                        .Text(FormatMoney(line.Amount, currency)).FontSize(9);
                }
            });

            // Totals
            col.Item().AlignRight().Width(240).Column(totals =>
            {
                totals.Spacing(4);
                AddTotalRow(totals, "Subtotal", FormatMoney(model.Subtotal, currency));

                if (model.DiscountAmount > 0m)
                {
                    AddTotalRow(totals, "Discount", $"-{FormatMoney(model.DiscountAmount, currency)}");
                }

                if (model.TaxPercent > 0m || model.TaxAmount > 0m)
                {
                    var taxLabel = $"{model.Firm.TaxLabel} ({model.TaxPercent:0.##}%)";
                    AddTotalRow(totals, taxLabel, FormatMoney(model.TaxAmount, currency));
                }

                totals.Item().PaddingTop(4).LineHorizontal(1).LineColor(accentHex);
                totals.Item().PaddingTop(4).Row(r =>
                {
                    r.RelativeItem().Text("Total Due").FontSize(12).Bold().FontColor(accentHex);
                    r.AutoItem().Text(FormatMoney(model.TotalAmount, currency)).FontSize(12).Bold().FontColor(accentHex);
                });
            });

            // Notes & Payment Instructions
            if (!string.IsNullOrWhiteSpace(model.PaymentInstructions))
            {
                col.Item().Background(Colors.Grey.Lighten4).Padding(10).Column(pi =>
                {
                    pi.Item().Text("PAYMENT INSTRUCTIONS").FontSize(8).Bold().FontColor(accentHex);
                    pi.Item().PaddingTop(3).Text(model.PaymentInstructions).FontSize(9);
                });
            }

            if (!string.IsNullOrWhiteSpace(model.Notes))
            {
                col.Item().Column(notes =>
                {
                    notes.Item().Text("NOTES").FontSize(8).Bold().FontColor(accentHex);
                    notes.Item().PaddingTop(3).Text(model.Notes).FontSize(9).FontColor(Colors.Grey.Darken2);
                });
            }
        });
    }

    private static void AddTotalRow(ColumnDescriptor totals, string label, string value)
    {
        totals.Item().Row(r =>
        {
            r.RelativeItem().Text(label).FontSize(9).FontColor(Colors.Grey.Darken2);
            r.AutoItem().Text(value).FontSize(9).SemiBold();
        });
    }

    private static void ComposeFooter(IContainer container)
    {
        container.AlignCenter().Text(text =>
        {
            text.DefaultTextStyle(x => x.FontSize(8).FontColor(Colors.Grey.Medium));
            text.Span("Page ");
            text.CurrentPageNumber();
            text.Span(" of ");
            text.TotalPages();
        });
    }

    private static string FormatMoney(decimal amount, string currency) =>
        $"{currency} {amount.ToString("N2", CultureInfo.InvariantCulture)}";

    private static bool IsValidHexColor(string? value) =>
        !string.IsNullOrWhiteSpace(value) && HexColorRegex().IsMatch(value);

    [GeneratedRegex("^#[0-9A-Fa-f]{6}$")]
    private static partial Regex HexColorRegex();
}
