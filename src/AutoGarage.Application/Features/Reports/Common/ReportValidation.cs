using AutoGarage.Application.Features.Finance;
using AutoGarage.Domain.Constants;

namespace AutoGarage.Application.Features.Reports.Common;

public static class ReportValidation
{
    public const int MaxReportDays = 3660;

    public const int MaxPageSize = 100;

    public const int MaxPage = 1_000_000;

    public const int MaxSearchLength = 250;

    private static readonly TimeSpan OmanOffset =
        TimeSpan.FromHours(4);


    public static DateOnly GetBusinessDate()
    {
        return DateOnly.FromDateTime(
            DateTimeOffset.UtcNow
                .ToOffset(OmanOffset)
                .DateTime);
    }


    public static (DateOnly FromDate, DateOnly ToDate)
        ValidateDateRange(
            DateOnly? requestedFromDate,
            DateOnly? requestedToDate)
    {
        var today = GetBusinessDate();

        var toDate = requestedToDate ?? today;

        var fromDate = requestedFromDate
            ?? new DateOnly(
                toDate.Year,
                toDate.Month,
                1);

        if (fromDate == DateOnly.MinValue ||
            toDate == DateOnly.MinValue)
        {
            throw new ArgumentException(
                "Provide valid report dates.");
        }

        if (fromDate > toDate)
        {
            throw new ArgumentException(
                "From date cannot be later than To date.");
        }

        if (toDate > today)
        {
            throw new ArgumentException(
                "Report dates cannot be in the future.");
        }

        var totalDays =
            toDate.DayNumber -
            fromDate.DayNumber + 1;

        if (totalDays > MaxReportDays)
        {
            throw new ArgumentException(
                "The report date range cannot exceed " +
                "3660 days.");
        }

        return (fromDate, toDate);
    }


    public static (
        DateTime StartDate,
        DateTime EndDateExclusive)
        GetDateBounds(
            DateOnly fromDate,
            DateOnly toDate)
    {
        if (fromDate > toDate ||
            fromDate == DateOnly.MinValue ||
            toDate == DateOnly.MaxValue)
        {
            throw new ArgumentException(
                "Invalid report date range.");
        }

        var startDate = fromDate.ToDateTime(
            TimeOnly.MinValue);

        var endDateExclusive = toDate
            .AddDays(1)
            .ToDateTime(TimeOnly.MinValue);

        return (startDate, endDateExclusive);
    }


    public static (int Page, int PageSize)
        NormalizePagination(
            int page,
            int pageSize)
    {
        page = Math.Clamp(
            page,
            1,
            MaxPage);

        pageSize = Math.Clamp(
            pageSize,
            1,
            MaxPageSize);

        return (page, pageSize);
    }

    public static string? NormalizeSearch(
        string? search)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return null;
        }

        search = search.Trim();

        if (search.Length > MaxSearchLength)
        {
            throw new ArgumentException(
                $"Search cannot exceed " +
                $"{MaxSearchLength} characters.");
        }

        return search;
    }


    public static Guid? ValidateOptionalId(
        Guid? id,
        string fieldName)
    {
        if (id.HasValue &&
            id.Value == Guid.Empty)
        {
            throw new ArgumentException(
                $"{fieldName} cannot be an empty GUID.");
        }

        return id;
    }


    public static string? NormalizePaymentStatus(
        string? paymentStatus)
    {
        if (string.IsNullOrWhiteSpace(paymentStatus))
        {
            return null;
        }

        return paymentStatus
            .Trim()
            .ToUpperInvariant() switch
        {
            "UNPAID" =>
                PaymentStatuses.Unpaid,

            "PARTIALLYPAID" =>
                PaymentStatuses.PartiallyPaid,

            "PAID" =>
                PaymentStatuses.Paid,

            _ => throw new ArgumentException(
                "PaymentStatus must be Unpaid, " +
                "PartiallyPaid or Paid.")
        };
    }


    public static string? NormalizePaymentMethod(
        string? paymentMethod)
    {
        if (string.IsNullOrWhiteSpace(paymentMethod))
        {
            return null;
        }

        var normalized =
            PaymentMethods.Normalize(paymentMethod);

        if (normalized is null)
        {
            throw new ArgumentException(
                "PaymentMethod must be Cash, Card, " +
                "Bank Transfer or Other.");
        }

        return normalized;
    }


    public static string? NormalizeStockStatus(
        string? stockStatus)
    {
        if (string.IsNullOrWhiteSpace(stockStatus))
        {
            return null;
        }

        return stockStatus
            .Trim()
            .ToUpperInvariant() switch
        {
            "OUTOFSTOCK" => "OutOfStock",

            "CRITICAL" => "Critical",

            "LOWSTOCK" => "LowStock",

            "INSTOCK" => "InStock",

            _ => throw new ArgumentException(
                "StockStatus must be OutOfStock, " +
                "Critical, LowStock or InStock.")
        };
    }


    public static FinanceDateRangeRequest
        ToFinanceRequest(
            DateOnly? requestedFromDate,
            DateOnly? requestedToDate)
    {
        var (fromDate, toDate) =
            ValidateDateRange(
                requestedFromDate,
                requestedToDate);

        return new FinanceDateRangeRequest
        {
            FromDate = fromDate,

            ToDate = toDate
        };
    }
}