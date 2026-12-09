namespace AutoGarage.Domain.Constants;

public static class NumberSequenceNames
{
    public const string SalesInvoice = "SalesInvoice";

    public const string Purchase = "Purchase";

    public const string DefaultSalesPrefix = "INV-";

    public const string DefaultPurchasePrefix = "PUR-";

    public const int DefaultNumberLength = 8;

    public const int MinimumNumberLength = 1;

    public const int MaximumNumberLength = 18;

    public const int MaximumPrefixLength = 20;
}