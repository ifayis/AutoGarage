using AutoGarage.Application.Features.Reports.Common;
using AutoGarage.Application.Features.Reports.Customers;
using AutoGarage.Application.Features.Reports.Expenses;
using AutoGarage.Application.Features.Reports.Export;
using AutoGarage.Application.Features.Reports.Financial;
using AutoGarage.Application.Features.Reports.Inventory;
using AutoGarage.Application.Features.Reports.ProductPerformance;
using AutoGarage.Application.Features.Reports.Purchases;
using AutoGarage.Application.Features.Reports.Sales;
using AutoGarage.Application.Features.Reports.StockMovements;
using AutoGarage.Application.Features.Reports.Suppliers;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Data;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Org.BouncyCastle.Bcpg.Sig;
using System.Collections;
using System.Data;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace AutoGarage.Infrastructure.Services;

public sealed class ReportExportService
    : IReportExportService
{
    private const int MaxExportRows = 10_000;

    private const int ExportPageSize = 100;

    private readonly IReportService _reportService;

    private readonly AutoGarageDbContext _context;

    public ReportExportService(
        IReportService reportService,
        AutoGarageDbContext context)
    {
        _reportService = reportService;
        _context = context;
    }

    public async Task<ReportExportResponse> ExportAsync(
        string reportType,
        ReportExportRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var normalizedType =
            NormalizeReportType(reportType);

        var format =
            NormalizeFormat(request.Format);

        ValidateFilters(normalizedType, request);

        // Freeze the reporting period before
        // retrieving multiple pages.

        if (UsesDateRange(normalizedType))
        {
            var (fromDate, toDate) =
                ReportValidation.ValidateDateRange(
                    request.FromDate,
                    request.ToDate);

            request.FromDate = fromDate;
            request.ToDate = toDate;
        }

        var strategy =
            _context.Database.CreateExecutionStrategy();

        var document = await strategy.ExecuteAsync(
            async () =>
            {
                await using var transaction =
                    await _context.Database
                        .BeginTransactionAsync(
                            IsolationLevel.Serializable,
                            cancellationToken);

                var result =
                    await BuildDocumentAsync(
                        normalizedType,
                        request,
                        cancellationToken);

                await transaction.CommitAsync(
                    cancellationToken);

                return result;
            });

        cancellationToken.ThrowIfCancellationRequested();

        // Generate the file after releasing
        // database transaction locks.

        var content = format == "xlsx"
            ? GenerateExcel(document, cancellationToken)
            : GenerateCsv(document, cancellationToken);

        var timestamp =
            DateTime.UtcNow
                .ToOffsetForOman()
                .ToString(
                    "yyyyMMdd_HHmmss",
                    CultureInfo.InvariantCulture);

        return new ReportExportResponse
        {
            Content = content,

            ContentType = format == "xlsx"
                ? "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
                : "text/csv; charset=utf-8",

            FileName =
                $"AutoGarage_{normalizedType}_{timestamp}.{format}"
        };
    }

    private async Task<ExportDocument> BuildDocumentAsync(
    string reportType,
    ReportExportRequest request,
    CancellationToken cancellationToken)
    {
        var document = new ExportDocument
        {
            Title =
                $"AutoGarage - {ToHeading(reportType)} Report"
        };

        document.Metadata.Add(
            new ExportField("Currency", "OMR"));

        document.Metadata.Add(
            new ExportField(
                "Generated At UTC",
                DateTime.UtcNow));

        document.Metadata.Add(
            new ExportField(
                "Report Type",
                reportType));

        switch (reportType)
        {
            case "sales":
                {
                    var filter = new SalesReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        CustomerId = request.CustomerId,
                        ProductId = request.ProductId,
                        PaymentStatus = request.PaymentStatus,
                        UnassignedCustomerOnly =
                            request.UnassignedCustomerOnly,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetSalesReportAsync,
                        cancellationToken);

                    break;
                }

            case "purchases":
                {
                    var filter = new PurchaseReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        SupplierId = request.SupplierId,
                        ProductId = request.ProductId,
                        PaymentStatus = request.PaymentStatus,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetPurchaseReportAsync,
                        cancellationToken);

                    break;
                }

            case "inventory":
                {
                    var filter = new InventoryReportRequest
                    {
                        ProductId = request.ProductId,
                        CategoryId = request.CategoryId,
                        Brand = request.Brand,
                        StockStatus = request.StockStatus,
                        LowStockOnly = request.LowStockOnly,
                        SortBy = request.SortBy,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetInventoryReportAsync,
                        cancellationToken);

                    break;
                }

            case "stock-movements":
                {
                    var filter = new StockMovementReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        ProductId = request.ProductId,
                        CategoryId = request.CategoryId,
                        InventoryLotId = request.InventoryLotId,
                        ReferenceId = request.ReferenceId,
                        MovementType = request.MovementType,
                        ReferenceType = request.ReferenceType,
                        Direction = request.Direction,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetStockMovementReportAsync,
                        cancellationToken);

                    break;
                }

            case "customers":
                {
                    var filter = new CustomerReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        CustomerId = request.CustomerId,
                        OutstandingOnly =
                            request.OutstandingOnly ?? false,
                        SortBy = request.SortBy,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetCustomerReportAsync,
                        cancellationToken);

                    break;
                }

            case "suppliers":
                {
                    var filter = new SupplierReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        SupplierId = request.SupplierId,
                        OutstandingOnly =
                            request.OutstandingOnly ?? false,
                        SortBy = request.SortBy,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetSupplierReportAsync,
                        cancellationToken);

                    break;
                }

            case "expenses":
                {
                    var filter = new ExpenseReportRequest
                    {
                        FromDate = request.FromDate,
                        ToDate = request.ToDate,
                        ExpenseCategoryId =
                            request.ExpenseCategoryId,
                        PaymentMethod = request.PaymentMethod,
                        RecoverableVATOnly =
                            request.RecoverableVATOnly,
                        SortBy = request.SortBy,
                        Search = request.Search
                    };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService.GetExpenseReportAsync,
                        cancellationToken);

                    break;
                }

            case "product-performance":
                {
                    var filter =
                        new ProductPerformanceReportRequest
                        {
                            FromDate = request.FromDate,
                            ToDate = request.ToDate,
                            ProductId = request.ProductId,
                            CategoryId = request.CategoryId,
                            Brand = request.Brand,
                            LossMakingOnly =
                                request.LossMakingOnly,
                            SortBy = request.SortBy,
                            Search = request.Search
                        };

                    await LoadPagedReportAsync(
                        document,
                        filter,
                        _reportService
                            .GetProductPerformanceReportAsync,
                        cancellationToken);

                    break;
                }

            case "profit-loss":
                {
                    var filter = CreateDateRequest(request);

                    var result =
                        await _reportService
                            .GetProfitLossReportAsync(
                                filter,
                                cancellationToken);

                    AddObject(document, result);

                    break;
                }

            case "cash-flow":
                {
                    var filter = CreateDateRequest(request);

                    var result =
                        await _reportService
                            .GetCashFlowReportAsync(
                                filter,
                                cancellationToken);

                    AddObject(document, result);

                    break;
                }

            case "vat":
                {
                    var filter = CreateDateRequest(request);

                    var result =
                        await _reportService
                            .GetVatReportAsync(
                                filter,
                                cancellationToken);

                    AddObject(document, result);

                    break;
                }

            case "receivables":
                {
                    var filter = new OutstandingReportRequest
                    {
                        Search = request.Search,

                        OutstandingOnly =
                            request.OutstandingOnly ?? true
                    };

                    await LoadOutstandingReportAsync(
                        document,
                        filter,
                        async (r, ct) =>
                        {
                            var result =
                                await _reportService
                                    .GetReceivablesReportAsync(
                                        r, ct);

                            return (
                                result.Items,
                                result.TotalCount);
                        },
                        cancellationToken);

                    break;
                }

            case "payables":
                {
                    var filter = new OutstandingReportRequest
                    {
                        Search = request.Search,

                        OutstandingOnly =
                            request.OutstandingOnly ?? true
                    };

                    await LoadOutstandingReportAsync(
                        document,
                        filter,
                        async (r, ct) =>
                        {
                            var result =
                                await _reportService
                                    .GetPayablesReportAsync(
                                        r, ct);

                            return (
                                result.Items,
                                result.TotalCount);
                        },
                        cancellationToken);

                    break;
                }

            default:
                throw new ArgumentException(
                    "Unsupported report type.");
        }

        AddFilterMetadata(
            document,
            reportType,
            request);

        return document;
    }

    private static ReportDateRangeRequest CreateDateRequest(
        ReportExportRequest request)
    {
        return new ReportDateRangeRequest
        {
            FromDate = request.FromDate,
            ToDate = request.ToDate
        };
    }

    private static async Task LoadPagedReportAsync<
    TRequest,
    TItem,
    TSummary>(
    ExportDocument document,
    TRequest request,
    Func<
        TRequest,
        CancellationToken,
        Task<ReportPagedResponse<TItem, TSummary>>> loader,
    CancellationToken cancellationToken)
    where TRequest : ReportPagedRequest
    where TSummary : class, new()
    {
        request.Page = 1;
        request.PageSize = ExportPageSize;

        var firstPage = await loader(
            request,
            cancellationToken);

        ValidateExportSize(firstPage.TotalCount);

        var table = CreateTable(
            "Report Data",
            typeof(TItem));

        AppendRows(table, firstPage.Items);

        AddObject(document, firstPage.Summary);

        var totalPages = (int)Math.Ceiling(
            firstPage.TotalCount /
            (double)ExportPageSize);

        for (var page = 2; page <= totalPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            request.Page = page;

            var result = await loader(
                request,
                cancellationToken);

            if (result.TotalCount != firstPage.TotalCount)
            {
                throw new InvalidOperationException(
                    "Report data changed during export.");
            }

            AppendRows(table, result.Items);
        }

        if (table.Rows.Count != firstPage.TotalCount)
        {
            throw new InvalidOperationException(
                "Export record count does not match " +
                "the report total.");
        }

        document.Tables.Insert(0, table);

        document.Metadata.Add(
            new ExportField(
                "Total Records",
                firstPage.TotalCount));
    }

    private static async Task LoadOutstandingReportAsync<TItem>(
        ExportDocument document,
        OutstandingReportRequest request,
        Func<
            OutstandingReportRequest,
            CancellationToken,
            Task<(IReadOnlyList<TItem> Items, int TotalCount)>> loader,
        CancellationToken cancellationToken)
    {
        request.Page = 1;
        request.PageSize = ExportPageSize;

        var firstPage = await loader(
            request,
            cancellationToken);

        ValidateExportSize(firstPage.TotalCount);

        var table = CreateTable(
            "Report Data",
            typeof(TItem));

        AppendRows(table, firstPage.Items);

        var totalPages = (int)Math.Ceiling(
            firstPage.TotalCount /
            (double)ExportPageSize);

        for (var page = 2; page <= totalPages; page++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            request.Page = page;

            var result = await loader(
                request,
                cancellationToken);

            if (result.TotalCount != firstPage.TotalCount)
            {
                throw new InvalidOperationException(
                    "Outstanding report data changed " +
                    "during export.");
            }

            AppendRows(table, result.Items);
        }

        if (table.Rows.Count != firstPage.TotalCount)
        {
            throw new InvalidOperationException(
                "Export record count does not match " +
                "the report total.");
        }

        document.Tables.Add(table);

        document.Metadata.Add(
            new ExportField(
                "Total Records",
                firstPage.TotalCount));

        // Calculate totals from the exported records,
        // not from an unrelated unfiltered summary.

        AddOutstandingSummary(document, table);
    }

    private static void AddOutstandingSummary(
        ExportDocument document,
        ExportTable table)
    {
        var totalProperties = new[]
        {
            "TotalSales",
            "TotalPurchaseAmount",
            "TotalPaid",
            "OutstandingBalance",
            "TotalInvoices",
            "TotalPurchases",
            "UnpaidInvoices",
            "PartiallyPaidInvoices",
            "PaidInvoices",
            "UnpaidPurchases",
            "PartiallyPaidPurchases",
            "PaidPurchases"
        };

        foreach (var propertyName in totalProperties)
        {
            var index = Array.FindIndex(
                table.Properties,
                p => p.Name == propertyName);

            if (index < 0)
                continue;

            var total = table.Rows.Sum(row =>
                row[index] == null
                    ? 0m
                    : Convert.ToDecimal(
                        row[index],
                        CultureInfo.InvariantCulture));

            document.Summary.Add(
                new ExportField(
                    ToHeading(propertyName),
                    total));
        }
    }

    private static void ValidateExportSize(int totalCount)
    {
        if (totalCount > MaxExportRows)
        {
            throw new ArgumentException(
                $"The export contains {totalCount:N0} records. " +
                $"The maximum is {MaxExportRows:N0}. " +
                "Apply additional filters and try again.");
        }
    }

    private static ExportTable CreateTable(
    string name,
    Type itemType)
    {
        return new ExportTable
        {
            Name = name,

            Properties = itemType
                .GetProperties(
                    BindingFlags.Public |
                    BindingFlags.Instance)
                .Where(p =>
                    p.CanRead &&
                    p.GetIndexParameters().Length == 0 &&
                    IsScalar(p.PropertyType))
                .ToArray()
        };
    }

    private static void AppendRows<T>(
        ExportTable table,
        IEnumerable<T> items)
    {
        foreach (var item in items)
        {
            if (item is null)
                continue;

            table.Rows.Add(
                table.Properties
                    .Select(p => p.GetValue(item))
                    .ToArray());
        }
    }

    private static void AddObject(
        ExportDocument document,
        object source)
    {
        var properties = source.GetType()
            .GetProperties(
                BindingFlags.Public |
                BindingFlags.Instance);

        foreach (var property in properties)
        {
            if (!property.CanRead ||
                property.GetIndexParameters().Length != 0)
            {
                continue;
            }

            var value = property.GetValue(source);

            if (IsScalar(property.PropertyType))
            {
                document.Summary.Add(
                    new ExportField(
                        ToHeading(property.Name),
                        value));

                continue;
            }

            if (value is not IEnumerable collection)
                continue;

            var elementType =
                GetCollectionElementType(
                    property.PropertyType);

            if (elementType == null ||
                IsScalar(elementType))
            {
                continue;
            }

            var table = CreateTable(
                ToHeading(property.Name),
                elementType);

            foreach (var item in collection)
            {
                if (item == null)
                    continue;

                table.Rows.Add(
                    table.Properties
                        .Select(p => p.GetValue(item))
                        .ToArray());
            }

            document.Tables.Add(table);
        }
    }

    private static Type? GetCollectionElementType(
        Type type)
    {
        if (type.IsArray)
            return type.GetElementType();

        var enumerableType = type
            .GetInterfaces()
            .Append(type)
            .FirstOrDefault(x =>
                x.IsGenericType &&
                x.GetGenericTypeDefinition() ==
                    typeof(IEnumerable<>));

        return enumerableType?
            .GetGenericArguments()
            .FirstOrDefault();
    }

    private static bool IsScalar(Type type)
    {
        type =
            Nullable.GetUnderlyingType(type) ?? type;

        return type.IsPrimitive ||
               type.IsEnum ||
               type == typeof(string) ||
               type == typeof(decimal) ||
               type == typeof(Guid) ||
               type == typeof(DateTime) ||
               type == typeof(DateTimeOffset) ||
               type == typeof(DateOnly) ||
               type == typeof(TimeOnly);
    }

    private static string ToHeading(string value)
    {
        var result = value
            .Replace("-", " ")
            .Replace("_", " ");

        result = Regex.Replace(
            result,
            "([A-Z]+)([A-Z][a-z])",
            "$1 $2");

        result = Regex.Replace(
            result,
            "([a-z0-9])([A-Z])",
            "$1 $2");

        return CultureInfo.InvariantCulture.TextInfo
            .ToTitleCase(result);
    }

    private static string NormalizeReportType(
    string reportType)
    {
        var normalized = reportType?
            .Trim()
            .ToLowerInvariant();

        return normalized switch
        {
            "sales" => normalized,
            "purchases" => normalized,
            "inventory" => normalized,
            "stock-movements" => normalized,
            "customers" => normalized,
            "suppliers" => normalized,
            "expenses" => normalized,
            "product-performance" => normalized,
            "profit-loss" => normalized,
            "cash-flow" => normalized,
            "vat" => normalized,
            "receivables" => normalized,
            "payables" => normalized,

            _ => throw new ArgumentException(
                "Unsupported report type.")
        };
    }

    private static string NormalizeFormat(string? format)
    {
        return format?.Trim().ToLowerInvariant() switch
        {
            "xlsx" => "xlsx",

            "excel" => "xlsx",

            "csv" => "csv",

            _ => throw new ArgumentException(
                "Format must be xlsx or csv.")
        };
    }

    private static bool UsesDateRange(string reportType)
    {
        return reportType != "inventory" &&
               reportType != "receivables" &&
               reportType != "payables";
    }

    private static HashSet<string> GetAllowedFilters(
        string reportType)
    {
        var names = reportType switch
        {
            "sales" =>
                "FromDate ToDate CustomerId ProductId " +
                "PaymentStatus UnassignedCustomerOnly Search",

            "purchases" =>
                "FromDate ToDate SupplierId ProductId " +
                "PaymentStatus Search",

            "inventory" =>
                "ProductId CategoryId Brand StockStatus " +
                "LowStockOnly SortBy Search",

            "stock-movements" =>
                "FromDate ToDate ProductId CategoryId " +
                "InventoryLotId ReferenceId MovementType " +
                "ReferenceType Direction Search",

            "customers" =>
                "FromDate ToDate CustomerId " +
                "OutstandingOnly SortBy Search",

            "suppliers" =>
                "FromDate ToDate SupplierId " +
                "OutstandingOnly SortBy Search",

            "expenses" =>
                "FromDate ToDate ExpenseCategoryId " +
                "PaymentMethod RecoverableVATOnly SortBy Search",

            "product-performance" =>
                "FromDate ToDate ProductId CategoryId " +
                "Brand LossMakingOnly SortBy Search",

            "profit-loss" or "cash-flow" or "vat" =>
                "FromDate ToDate",

            "receivables" or "payables" =>
                "OutstandingOnly Search",

            _ => string.Empty
        };

        return names.Split(
                ' ',
                StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static void ValidateFilters(
        string reportType,
        ReportExportRequest request)
    {
        var allowed = GetAllowedFilters(reportType);

        foreach (var property in
            typeof(ReportExportRequest).GetProperties())
        {
            if (property.Name == nameof(request.Format))
                continue;

            var value = property.GetValue(request);

            var supplied = value switch
            {
                null => false,

                string text =>
                    !string.IsNullOrWhiteSpace(text),

                bool flag when
                    property.PropertyType == typeof(bool)
                        => flag,

                _ => true
            };

            if (supplied && !allowed.Contains(property.Name))
            {
                throw new ArgumentException(
                    $"{property.Name} is not supported " +
                    $"for the {reportType} report.");
            }
        }
    }

    private static void AddFilterMetadata(
        ExportDocument document,
        string reportType,
        ReportExportRequest request)
    {
        var allowed = GetAllowedFilters(reportType);

        foreach (var property in
            typeof(ReportExportRequest).GetProperties())
        {
            if (!allowed.Contains(property.Name))
                continue;

            var value = property.GetValue(request);

            if (property.Name == nameof(request.OutstandingOnly))
            {
                value = request.OutstandingOnly ??
                    (reportType == "receivables" ||
                     reportType == "payables");
            }

            if (value == null)
                continue;

            if (value is string text &&
                string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            document.Metadata.Add(
                new ExportField(
                    ToHeading(property.Name),
                    value));
        }
    }

    private static byte[] GenerateExcel(
    ExportDocument document,
    CancellationToken cancellationToken)
    {
        using var workbook = new XLWorkbook();

        WriteFieldSheet(
            workbook,
            "Report Information",
            document.Metadata);

        if (document.Summary.Count > 0)
        {
            WriteFieldSheet(
                workbook,
                "Summary",
                document.Summary);
        }

        foreach (var table in document.Tables)
        {
            cancellationToken.ThrowIfCancellationRequested();

            WriteTableSheet(
                workbook,
                table,
                cancellationToken);
        }

        using var stream = new MemoryStream();

        workbook.SaveAs(stream);

        return stream.ToArray();
    }

    private static void WriteFieldSheet(
        XLWorkbook workbook,
        string sheetName,
        IReadOnlyList<ExportField> fields)
    {
        var worksheet =
            workbook.Worksheets.Add(sheetName);

        worksheet.Cell(1, 1).Value = "Description";

        worksheet.Cell(1, 2).Value = "Value";

        StyleHeader(
            worksheet.Range(1, 1, 1, 2));

        var row = 2;

        foreach (var field in fields)
        {
            worksheet.Cell(row, 1).Value =
                field.Name;

            SetExcelValue(
                worksheet.Cell(row, 2),
                field.Value,
                field.Name);

            row++;
        }

        worksheet.Column(1).Width = 48;

        worksheet.Column(2).Width = 30;

        worksheet.SheetView.FreezeRows(1);
    }

    private static void WriteTableSheet(
        XLWorkbook workbook,
        ExportTable table,
        CancellationToken cancellationToken)
    {
        var worksheet =
            workbook.Worksheets.Add(
                GetUniqueSheetName(
                    workbook,
                    table.Name));

        var columnCount = table.Properties.Length;

        if (columnCount == 0)
            return;

        for (var column = 0;
             column < columnCount;
             column++)
        {
            worksheet.Cell(1, column + 1).Value =
                ToHeading(
                    table.Properties[column].Name);
        }

        StyleHeader(
            worksheet.Range(
                1, 1, 1, columnCount));

        for (var row = 0;
             row < table.Rows.Count;
             row++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            for (var column = 0;
                 column < columnCount;
                 column++)
            {
                SetExcelValue(
                    worksheet.Cell(
                        row + 2,
                        column + 1),

                    table.Rows[row][column],

                    table.Properties[column].Name);
            }
        }

        if (table.Rows.Count > 0)
        {
            worksheet.Range(
                    1,
                    1,
                    table.Rows.Count + 1,
                    columnCount)
                .SetAutoFilter();
        }

        worksheet.SheetView.FreezeRows(1);

        // Sample the first 100 records for
        // column sizing instead of scanning all rows.

        var lastSizingRow =
            Math.Min(table.Rows.Count + 1, 101);

        for (var column = 1;
             column <= columnCount;
             column++)
        {
            var excelColumn =
                worksheet.Column(column);

            excelColumn.AdjustToContents(
                1,
                lastSizingRow);

            excelColumn.Width =
                Math.Clamp(
                    excelColumn.Width + 2,
                    12d,
                    45d);
        }
    }

    private static void StyleHeader(IXLRange range)
    {
        range.Style.Fill.BackgroundColor =
            XLColor.FromHtml("#1E293B");

        range.Style.Font.FontColor =
            XLColor.White;

        range.Style.Font.Bold = true;

        range.Style.Alignment.Vertical =
            XLAlignmentVerticalValues.Center;

        range.Style.Alignment.WrapText = true;

        range.Worksheet.Row(
            range.RangeAddress.FirstAddress.RowNumber)
            .Height = 28;
    }

    private static string GetUniqueSheetName(
        XLWorkbook workbook,
        string name)
    {
        var clean = Regex.Replace(
            name,
            @"[\[\]\:\*\?\/\\]",
            " ");

        clean = clean.Trim().Trim('\'');

        if (string.IsNullOrWhiteSpace(clean))
            clean = "Report";

        if (clean.Length > 31)
            clean = clean[..31];

        var candidate = clean;
        var suffix = 1;

        while (workbook.Worksheets.Any(x =>
            string.Equals(
                x.Name,
                candidate,
                StringComparison.OrdinalIgnoreCase)))
        {
            var ending = $"_{suffix++}";

            candidate =
                clean[..Math.Min(
                    clean.Length,
                    31 - ending.Length)] +
                ending;
        }

        return candidate;
    }

    private static void SetExcelValue(
        IXLCell cell,
        object? value,
        string propertyName)
    {
        if (value == null)
            return;

        switch (value)
        {
            case decimal amount:

                // Excel stores numeric values with
                // approximately 15 significant digits.
                // Preserve unusually large decimals as text.

                if (amount >= 1_000_000_000_000m ||
                    amount <= -1_000_000_000_000m)
                {
                    cell.Value = amount.ToString(
                        CultureInfo.InvariantCulture);

                    cell.Style.NumberFormat.Format = "@";

                    break;
                }

                cell.Value = (double)amount;

                cell.Style.NumberFormat.Format =
                    GetDecimalFormat(propertyName);

                break;

            case int number:
                cell.Value = number;
                break;

            case long number:

                if (number > 999_999_999_999_999L ||
                    number < -999_999_999_999_999L)
                {
                    cell.Value = number.ToString(
                        CultureInfo.InvariantCulture);
                }
                else
                {
                    cell.Value = (double)number;
                }

                break;

            case double number:
                cell.Value = number;
                break;

            case float number:
                cell.Value = (double)number;
                break;

            case bool flag:
                cell.Value = flag;
                break;

            case DateOnly date:

                cell.Value =
                    date.ToDateTime(TimeOnly.MinValue);

                cell.Style.NumberFormat.Format =
                    "dd mmm yyyy";

                break;

            case DateTime dateTime:

                cell.Value = dateTime;

                cell.Style.NumberFormat.Format =
                    "dd mmm yyyy hh:mm:ss";

                break;

            case DateTimeOffset offset:

                cell.Value = offset.ToString(
                    "O",
                    CultureInfo.InvariantCulture);

                break;

            default:

                // Assign a text value, never FormulaA1.

                cell.Value =
                    Convert.ToString(
                        value,
                        CultureInfo.InvariantCulture)
                    ?? string.Empty;

                break;
        }
    }

    private static string GetDecimalFormat(
        string propertyName)
    {
        var normalized =
            propertyName.Replace(" ", string.Empty);

        if (normalized.Contains(
                "Margin",
                StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains(
                "VATRate",
                StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains(
                "Percentage",
                StringComparison.OrdinalIgnoreCase))
        {
            return "0.00";
        }

        return "#,##0.000";
    }

    private static byte[] GenerateCsv(
    ExportDocument document,
    CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();

        WriteCsvRow(
            builder,
            new object?[] { document.Title });

        builder.Append("\r\n");

        WriteCsvRow(
            builder,
            new object?[]
            {
                "Report Information"
            });

        WriteCsvRow(
            builder,
            new object?[]
            {
                "Description",
                "Value"
            });

        foreach (var field in document.Metadata)
        {
            WriteCsvRow(
                builder,
                new[] { field.Name, field.Value });
        }

        if (document.Summary.Count > 0)
        {
            builder.Append("\r\n");

            WriteCsvRow(
                builder,
                new object?[] { "Summary" });

            WriteCsvRow(
                builder,
                new object?[]
                {
                    "Description",
                    "Value"
                });

            foreach (var field in document.Summary)
            {
                WriteCsvRow(
                    builder,
                    new[] { field.Name, field.Value });
            }
        }

        foreach (var table in document.Tables)
        {
            cancellationToken.ThrowIfCancellationRequested();

            builder.Append("\r\n");

            WriteCsvRow(
                builder,
                new object?[] { table.Name });

            WriteCsvRow(
                builder,
                table.Properties
                    .Select(p =>
                        (object?)ToHeading(p.Name)));

            foreach (var row in table.Rows)
            {
                cancellationToken.ThrowIfCancellationRequested();

                WriteCsvRow(builder, row);
            }
        }

        // UTF-8 BOM improves compatibility with
        // Excel and multilingual customer names.

        var encoding = new UTF8Encoding(true);

        var preamble = encoding.GetPreamble();

        var content =
            encoding.GetBytes(builder.ToString());

        return preamble.Concat(content).ToArray();
    }

    private static void WriteCsvRow(
        StringBuilder builder,
        IEnumerable<object?> values)
    {
        builder.Append(
            string.Join(
                ",",
                values.Select(EscapeCsv)));

        builder.Append("\r\n");
    }

    private static string EscapeCsv(object? value)
    {
        if (value == null)
            return "\"\"";

        var text = value switch
        {
            decimal amount =>
                amount.ToString(
                    "0.000",
                    CultureInfo.InvariantCulture),

            DateOnly date =>
                date.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture),

            DateTime dateTime =>
                dateTime.ToString(
                    "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture),

            DateTimeOffset offset =>
                offset.ToString(
                    "O",
                    CultureInfo.InvariantCulture),

            IFormattable formattable =>
                formattable.ToString(
                    null,
                    CultureInfo.InvariantCulture),

            _ => value.ToString() ?? string.Empty
        };

        // Protect text values from spreadsheet
        // formula injection.

        if (value is string)
        {
            var trimmed = text.TrimStart();

            if (text.StartsWith('\t') ||
                text.StartsWith('\r') ||
                text.StartsWith('\n') ||
                (trimmed.Length > 0 &&
                 trimmed[0] is '=' or '+' or '-' or '@'))
            {
                text = "'" + text;
            }
        }

        // Escape embedded quotes and preserve
        // commas and multiline text.

        text = text.Replace("\"", "\"\"");

        return $"\"{text}\"";
    }

    private sealed class ExportDocument
    {
        public string Title { get; set; }
            = string.Empty;

        public List<ExportField> Metadata { get; }
            = new();

        public List<ExportField> Summary { get; }
            = new();

        public List<ExportTable> Tables { get; }
            = new();
    }

    private sealed record ExportField(
        string Name,
        object? Value);

    private sealed class ExportTable
    {
        public string Name { get; set; }
            = string.Empty;

        public PropertyInfo[] Properties { get; set; }
            = Array.Empty<PropertyInfo>();

        public List<object?[]> Rows { get; }
            = new();
    }
}

internal static class ReportExportDateExtensions
{
    public static DateTime ToOffsetForOman(
        this DateTime utcDateTime)
    {
        return utcDateTime.AddHours(4);
    }
}