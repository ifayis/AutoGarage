namespace AutoGarage.Application.Features.Finance;

public sealed class VatSummaryResponse
{
    public DateOnly FromDate { get; set; }

    public DateOnly ToDate { get; set; }

    public string CurrencyCode { get; set; } = "OMR";

    public decimal OutputVAT { get; set; }

    public decimal PurchaseVAT { get; set; }

    public decimal ExpenseVAT { get; set; }

    public decimal RecoverableExpenseVAT { get; set; }

    public decimal NonRecoverableExpenseVAT =>
        ExpenseVAT - RecoverableExpenseVAT;

    public decimal TotalRecordedInputVAT =>
        PurchaseVAT + ExpenseVAT;

    public decimal? RecoverablePurchaseVAT => null;

    public decimal ConfirmedRecoverableInputVAT =>
        RecoverableExpenseVAT;

    public decimal VATBeforePurchaseRecovery =>
        OutputVAT - RecoverableExpenseVAT;

    public decimal EstimatedNetVATIfAllPurchaseVATRecoverable =>
        OutputVAT - PurchaseVAT - RecoverableExpenseVAT;

    public bool IsPurchaseVATRecoveryVerified => false;

    public decimal? FinalNetVAT =>
        null;
}