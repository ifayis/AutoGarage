namespace AutoGarage.Application.Common.Utilities;

public static class OmrAmountInWords
{
    private static readonly string[] Units =
    {
        "Zero",
        "One",
        "Two",
        "Three",
        "Four",
        "Five",
        "Six",
        "Seven",
        "Eight",
        "Nine",
        "Ten",
        "Eleven",
        "Twelve",
        "Thirteen",
        "Fourteen",
        "Fifteen",
        "Sixteen",
        "Seventeen",
        "Eighteen",
        "Nineteen"
    };

    private static readonly string[] Tens =
    {
        "",
        "",
        "Twenty",
        "Thirty",
        "Forty",
        "Fifty",
        "Sixty",
        "Seventy",
        "Eighty",
        "Ninety"
    };

    private static readonly string[] Scales =
    {
        "",
        "Thousand",
        "Million",
        "Billion",
        "Trillion",
        "Quadrillion",
        "Quintillion"
    };

    private const decimal MaximumAmount =
        999999999999999.999m;

    public static string Convert(decimal amount)
    {
        if (amount < 0m)
        {
            throw new ArgumentException(
                "Invoice amount cannot be negative.",
                nameof(amount));
        }

        if (amount > MaximumAmount)
        {
            throw new ArgumentException(
                "Invoice amount exceeds the supported range.",
                nameof(amount));
        }

        if (decimal.Round(amount, 3) != amount)
        {
            throw new ArgumentException(
                "OMR amounts must not exceed " +
                "three decimal places.",
                nameof(amount));
        }

        var rials = (long)decimal.Truncate(amount);

        var baisas = (int)(
            (amount - rials) * 1000m);

        var parts = new List<string>();

        if (rials > 0 || baisas == 0)
        {
            var rialText = rials == 1
                ? "Rial"
                : "Rials";

            parts.Add(
                $"{ConvertInteger(rials)} {rialText}");
        }

        if (baisas > 0)
        {
            var baisaText = baisas == 1
                ? "Baisa"
                : "Baisas";

            parts.Add(
                $"{ConvertInteger(baisas)} {baisaText}");
        }

        return string.Join(" and ", parts) + " Only";
    }

    private static string ConvertInteger(long number)
    {
        if (number == 0)
            return Units[0];

        var parts = new List<string>();

        var scaleIndex = 0;

        while (number > 0)
        {
            var group = (int)(number % 1000);

            if (group > 0)
            {
                var groupText = ConvertGroup(group);

                if (!string.IsNullOrEmpty(
                        Scales[scaleIndex]))
                {
                    groupText +=
                        " " + Scales[scaleIndex];
                }

                parts.Insert(0, groupText);
            }

            number /= 1000;

            scaleIndex++;
        }

        return string.Join(" ", parts);
    }

    private static string ConvertGroup(int number)
    {
        var parts = new List<string>();

        if (number >= 100)
        {
            parts.Add(
                Units[number / 100] + " Hundred");

            number %= 100;
        }

        if (number >= 20)
        {
            parts.Add(Tens[number / 10]);

            number %= 10;
        }

        if (number > 0)
        {
            parts.Add(Units[number]);
        }

        return string.Join(" ", parts);
    }
}