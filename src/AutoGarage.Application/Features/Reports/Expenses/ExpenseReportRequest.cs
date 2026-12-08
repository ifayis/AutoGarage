using AutoGarage.Application.Features.Reports.Common;

namespace AutoGarage.Application.Features.Reports.Expenses;

public sealed class ExpenseReportRequest
    : ReportDatePagedRequest
{
    public Guid? ExpenseCategoryId { get; set; }

    public string? PaymentMethod { get; set; }

    public bool RecoverableVATOnly { get; set; }

    public string? SortBy { get; set; } = "Date";
}