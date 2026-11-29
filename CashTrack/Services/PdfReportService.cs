using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CashTrack.Services;

/// <summary>
/// QuestPDF implementation that builds clean, printable CashTrack expense reports.
/// </summary>
public class PdfReportService : IPdfReportService
{
    private static readonly string PrimaryBlue = "#0d6efd";
    private static readonly string LightGrayBg = "#f8f9fa";
    private static readonly string BorderGray = "#dee2e6";
    private static readonly string MutedText = "#6c757d";

    public byte[] GenerateExpenseReportPdf(ExpenseReportData data)
    {
        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor(Colors.Grey.Darken4));

                page.Header().Element(header => ComposeHeader(header, data));
                page.Content().Element(content => ComposeContent(content, data));
                page.Footer().Element(footer => ComposeFooter(footer, data.GeneratedAtUtc));
            });
        });

        return document.GeneratePdf();
    }

    private static void ComposeHeader(IContainer container, ExpenseReportData data)
    {
        container.PaddingBottom(14).BorderBottom(1).BorderColor(BorderGray).Row(row =>
        {
            row.RelativeItem().Column(col =>
            {
                col.Item().Text(data.Title).FontSize(20).SemiBold().FontColor(PrimaryBlue);
                col.Item().PaddingTop(4).Text(text =>
                {
                    text.Span("User: ").SemiBold();
                    text.Span(data.UserName);
                });
                col.Item().Text(text =>
                {
                    text.Span("Period: ").SemiBold();
                    text.Span(data.PeriodLabel);
                });
                col.Item().Text(text =>
                {
                    text.Span("Categories: ").SemiBold();
                    text.Span(data.CategoryScopeLabel);
                });
            });

            row.ConstantItem(155)
                .Background(LightGrayBg)
                .Border(1)
                .BorderColor(BorderGray)
                .Padding(10)
                .AlignMiddle()
                .Column(col =>
                {
                    col.Item().AlignRight().Text("GRAND TOTAL").FontSize(8).SemiBold().FontColor(MutedText);
                    col.Item().AlignRight().Text(FormatCurrency(data.GrandTotal)).FontSize(16).Bold().FontColor(PrimaryBlue);
                    col.Item().AlignRight().Text($"{data.Expenses.Count} {(data.Expenses.Count == 1 ? "expense" : "expenses")}")
                        .FontSize(8)
                        .FontColor(MutedText);
                });
        });
    }

    private static void ComposeContent(IContainer container, ExpenseReportData data)
    {
        container.PaddingVertical(14).Column(col =>
        {
            col.Spacing(16);

            if (data.Expenses.Count == 0)
            {
                col.Item()
                    .Background(LightGrayBg)
                    .Border(1)
                    .BorderColor(BorderGray)
                    .Padding(20)
                    .AlignCenter()
                    .Text("No expenses were recorded for the selected period and category filters.")
                    .FontColor(MutedText);
                return;
            }

            // Section 1: Totals per Category
            col.Item().Column(section =>
            {
                section.Spacing(6);
                section.Item().Text("Totals by Category").FontSize(13).SemiBold();
                section.Item().Element(c => ComposeCategoryTotalsTable(c, data));
            });

            // Section 2: Detailed Expenses Table
            col.Item().Column(section =>
            {
                section.Spacing(6);
                section.Item().Text("Expenses Detail").FontSize(13).SemiBold();
                section.Item().Element(c => ComposeExpensesTable(c, data));
            });
        });
    }

    private static void ComposeCategoryTotalsTable(IContainer container, ExpenseReportData data)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(4);
                columns.RelativeColumn(1.5f);
                columns.RelativeColumn(2);
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCellStyle).Text("Category");
                header.Cell().Element(HeaderCellStyle).AlignRight().Text("Entries");
                header.Cell().Element(HeaderCellStyle).AlignRight().Text("Total");
            });

            for (var i = 0; i < data.CategoryTotals.Count; i++)
            {
                var item = data.CategoryTotals[i];
                var bg = i % 2 == 1 ? LightGrayBg : "#ffffff";

                table.Cell().Element(c => DataCellStyle(c, bg)).Row(r =>
                {
                    r.ConstantItem(8).Height(8).AlignMiddle().Background(SafeHexColor(item.CategoryColor));
                    r.ConstantItem(6);
                    r.RelativeItem().Text(item.CategoryName).SemiBold();
                });

                table.Cell().Element(c => DataCellStyle(c, bg)).AlignRight().Text(item.ExpenseCount.ToString(CultureInfo.InvariantCulture));
                table.Cell().Element(c => DataCellStyle(c, bg)).AlignRight().Text(FormatCurrency(item.TotalAmount)).SemiBold();
            }

            // Grand Total footer row
            table.Cell().Element(FooterCellStyle).Text("Grand Total");
            table.Cell().Element(FooterCellStyle).AlignRight().Text(data.Expenses.Count.ToString(CultureInfo.InvariantCulture));
            table.Cell().Element(FooterCellStyle).AlignRight().Text(FormatCurrency(data.GrandTotal));
        });
    }

    private static void ComposeExpensesTable(IContainer container, ExpenseReportData data)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.ConstantColumn(80);   // Date
                columns.RelativeColumn(2.2f); // Category
                columns.RelativeColumn(3.8f); // Note
                columns.ConstantColumn(85);   // Amount
            });

            table.Header(header =>
            {
                header.Cell().Element(HeaderCellStyle).Text("Date");
                header.Cell().Element(HeaderCellStyle).Text("Category");
                header.Cell().Element(HeaderCellStyle).Text("Note");
                header.Cell().Element(HeaderCellStyle).AlignRight().Text("Amount");
            });

            for (var i = 0; i < data.Expenses.Count; i++)
            {
                var expense = data.Expenses[i];
                var bg = i % 2 == 1 ? LightGrayBg : "#ffffff";

                table.Cell().Element(c => DataCellStyle(c, bg))
                    .Text(expense.ExpenseDate.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture));

                table.Cell().Element(c => DataCellStyle(c, bg)).Row(r =>
                {
                    r.ConstantItem(8).Height(8).AlignMiddle().Background(SafeHexColor(expense.CategoryColor));
                    r.ConstantItem(6);
                    r.RelativeItem().Text(expense.CategoryName);
                });

                table.Cell().Element(c => DataCellStyle(c, bg))
                    .Text(string.IsNullOrWhiteSpace(expense.Note) ? "—" : expense.Note)
                    .FontColor(string.IsNullOrWhiteSpace(expense.Note) ? MutedText : Colors.Grey.Darken4);

                table.Cell().Element(c => DataCellStyle(c, bg))
                    .AlignRight()
                    .Text(FormatCurrency(expense.Amount))
                    .SemiBold();
            }

            // Grand Total footer row
            table.Cell().ColumnSpan(3).Element(FooterCellStyle).AlignRight().Text("Grand Total");
            table.Cell().Element(FooterCellStyle).AlignRight().Text(FormatCurrency(data.GrandTotal));
        });
    }

    private static void ComposeFooter(IContainer container, DateTime generatedAtUtc)
    {
        container.PaddingTop(8).BorderTop(1).BorderColor(BorderGray).Row(row =>
        {
            row.RelativeItem()
                .Text($"Generated {generatedAtUtc:yyyy-MM-dd HH:mm} UTC • CashTrack")
                .FontSize(8)
                .FontColor(MutedText);

            row.ConstantItem(100).AlignRight().Text(text =>
            {
                text.DefaultTextStyle(x => x.FontSize(8).FontColor(MutedText));
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        });
    }

    private static IContainer HeaderCellStyle(IContainer container) =>
        container
            .Background(PrimaryBlue)
            .PaddingVertical(6)
            .PaddingHorizontal(8)
            .DefaultTextStyle(x => x.FontSize(9).SemiBold().FontColor(Colors.White));

    private static IContainer DataCellStyle(IContainer container, string backgroundHex) =>
        container
            .Background(backgroundHex)
            .BorderBottom(0.5f)
            .BorderColor(BorderGray)
            .PaddingVertical(5)
            .PaddingHorizontal(8);

    private static IContainer FooterCellStyle(IContainer container) =>
        container
            .Background(LightGrayBg)
            .BorderTop(1)
            .BorderColor(PrimaryBlue)
            .PaddingVertical(6)
            .PaddingHorizontal(8)
            .DefaultTextStyle(x => x.FontSize(10).Bold());

    private static string FormatCurrency(decimal amount) =>
        amount.ToString("C2", CultureInfo.CurrentCulture);

    private static string SafeHexColor(string? hex) =>
        !string.IsNullOrWhiteSpace(hex) && hex.StartsWith('#') && (hex.Length == 4 || hex.Length == 7)
            ? hex
            : "#6c757d";
}

