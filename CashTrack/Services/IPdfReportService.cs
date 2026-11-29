namespace CashTrack.Services;

/// <summary>
/// Single expense line item rendered in the PDF report table.
/// </summary>
public class ExpenseReportRow
{
    public DateTime ExpenseDate { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#6c757d";
    public string? Note { get; set; }
    public decimal Amount { get; set; }
}

/// <summary>
/// Per-category subtotal rendered in the PDF report summary.
/// </summary>
public class CategoryReportTotal
{
    public string CategoryName { get; set; } = string.Empty;
    public string CategoryColor { get; set; } = "#6c757d";
    public int ExpenseCount { get; set; }
    public decimal TotalAmount { get; set; }
}

/// <summary>
/// Complete user-scoped payload passed to IPdfReportService.
/// </summary>
public class ExpenseReportData
{
    public string Title { get; set; } = "CashTrack Expense Report";
    public string UserName { get; set; } = string.Empty;
    public string PeriodLabel { get; set; } = string.Empty;
    public string CategoryScopeLabel { get; set; } = "All Categories";
    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;
    public List<ExpenseReportRow> Expenses { get; set; } = new();
    public List<CategoryReportTotal> CategoryTotals { get; set; } = new();
    public decimal GrandTotal { get; set; }
}

/// <summary>
/// Generates downloadable PDF expense reports using QuestPDF.
/// </summary>
public interface IPdfReportService
{
    byte[] GenerateExpenseReportPdf(ExpenseReportData data);
}

