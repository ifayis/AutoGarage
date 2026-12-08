namespace AutoGarage.Domain.Constants;

public static class PaymentMethods
{
    public const string Cash = "Cash";

    public const string Card = "Card";

    public const string BankTransfer = "Bank Transfer";

    public const string Other = "Other";

    public static IReadOnlyList<string> All { get; }
        = Array.AsReadOnly(new[]
        {
            Cash,
            Card,
            BankTransfer,
            Other
        });

    public static string? Normalize(string? paymentMethod)
    {
        if (string.IsNullOrWhiteSpace(paymentMethod))
            return null;

        return All.FirstOrDefault(x =>
            string.Equals(
                x,
                paymentMethod.Trim(),
                StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsValid(string? paymentMethod)
    {
        return Normalize(paymentMethod) is not null;
    }
}