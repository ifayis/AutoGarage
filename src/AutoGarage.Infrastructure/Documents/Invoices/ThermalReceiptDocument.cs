using System.Globalization;
using AutoGarage.Application.Features.Invoices;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoGarage.Infrastructure.Documents.Invoices;

public sealed class ThermalReceiptDocument : IDocument
{
    private readonly SaleInvoiceResponse _invoice;
    private readonly string _paperSize;

    private const string EnglishFont = "Noto Sans";
    private const string ArabicFont = "Noto Sans Arabic";

    public ThermalReceiptDocument(
        SaleInvoiceResponse invoice,
        string paperSize)
    {
        _invoice = invoice
            ?? throw new ArgumentNullException(nameof(invoice));

        if (paperSize is not ("80mm" or "58mm"))
        {
            throw new ArgumentException(
                "Receipt paper size must be 80mm or 58mm.");
        }

        _paperSize = paperSize;
    }

    public DocumentMetadata GetMetadata()
    {
        return DocumentMetadata.Default;
    }

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            var width = _paperSize == "80mm"
                ? 80f
                : 58f;

            page.ContinuousSize(
                width,
                Unit.Millimetre);

            page.Margin(
                3,
                Unit.Millimetre);

            page.PageColor(Colors.White);

            page.DefaultTextStyle(style => style
                .FontFamily(EnglishFont, ArabicFont)
                .FontSize(_paperSize == "80mm" ? 8 : 7));

            page.Content().Column(column =>
            {
                column.Spacing(3);

                column.Item().Element(ComposeHeader);

                column.Item().Element(ComposeDivider);

                column.Item().Element(ComposeInvoiceDetails);

                column.Item().Element(ComposeDivider);

                column.Item().Element(ComposeItems);

                column.Item().Element(ComposeDivider);

                column.Item().Element(ComposeTotals);

                column.Item().Element(ComposeDivider);

                column.Item().Element(ComposeFooter);
            });
        });
    }

    private void ComposeHeader(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(2);

            if (_invoice.ShowCompanyLogo &&
                _invoice.CompanyLogo is { Length: > 0 })
            {
                column.Item()
                    .AlignCenter()
                    .Width(_paperSize == "80mm" ? 75 : 60)
                    .Height(_paperSize == "80mm" ? 36 : 28)
                    .Image(_invoice.CompanyLogo)
                    .FitArea();
            }

            column.Item()
                .AlignCenter()
                .Text(_invoice.CompanyName)
                .FontSize(_paperSize == "80mm" ? 12 : 10)
                .Bold();

            if (!string.IsNullOrWhiteSpace(
                    _invoice.ArabicCompanyName))
            {
                column.Item()
                    .AlignCenter()
                    .ContentFromRightToLeft()
                    .Text(_invoice.ArabicCompanyName)
                    .FontFamily(ArabicFont)
                    .FontSize(10);
            }

            AddCenteredText(
                column,
                _invoice.CompanyAddressLine1);

            AddCenteredText(
                column,
                _invoice.CompanyAddressLine2);

            AddCenteredText(
                column,
                _invoice.CompanyCity);

            AddCenteredText(
                column,
                _invoice.CompanyCountry);

            AddCenteredText(
                column,
                Prefix("GSM", _invoice.CompanyPhone1));

            AddCenteredText(
                column,
                Prefix("GSM", _invoice.CompanyPhone2));

            AddCenteredText(
                column,
                Prefix("P.O. Box", _invoice.CompanyPOBox));

            AddCenteredText(
                column,
                Prefix("Postal Code", _invoice.CompanyPostalCode));

            if (_invoice.ShowCRNumber)
            {
                AddCenteredText(
                    column,
                    Prefix("CR No", _invoice.CompanyCRNumber));
            }

            if (_invoice.ShowVATIN ||
                _invoice.VATAmount > 0m ||
                _invoice.Items.Any(x => x.VATRate > 0m))
            {
                AddCenteredText(
                    column,
                    Prefix("VATIN", _invoice.CompanyVATIN));
            }

            column.Item()
                .PaddingTop(4)
                .AlignCenter()
                .Text(_invoice.InvoiceTitle)
                .FontSize(11)
                .Bold();

            if (_invoice.IsCancelled)
            {
                column.Item()
                    .AlignCenter()
                    .Border(1)
                    .Padding(3)
                    .Text("CANCELLED")
                    .Bold();
            }

            if (!_invoice.IsLatestRevision)
            {
                column.Item()
                    .AlignCenter()
                    .Text("HISTORICAL REVISION")
                    .Bold();
            }

            if (_invoice.IsLegacyReconstruction)
            {
                column.Item()
                    .Border(0.5f)
                    .Padding(3)
                    .Text(
                        "RECONSTRUCTED INVOICE: " +
                        "Historical master details may differ " +
                        "from the original invoice.")
                    .FontSize(7);
            }
        });
    }

    private void ComposeInvoiceDetails(
        IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(2);

            column.Item()
                .Text($"Invoice No: {_invoice.InvoiceNumber}").Bold();

            column.Item()
                .Text(
                    $"Date: " +
                    _invoice.SaleDate.ToString(
                        "dd/MM/yyyy HH:mm", System.Globalization.CultureInfo.InvariantCulture));

            column.Item()
                .Element(ComposeDivider);

            column.Item()
                .Text($"Customer: {_invoice.CustomerName}")
                .Bold();

            if (_invoice.ShowCustomerDetails)
            {
                AddText(
                    column,
                    Prefix(
                        "Mobile",
                        _invoice.CustomerMobileNumber));
            }
        });
    }

    private void ComposeItems(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            column.Item().Row(row =>
            {
                row.RelativeItem()
                    .Text("Item / Qty x Price")
                    .Bold();

                row.ConstantItem(55)
                    .AlignRight()
                    .Text("Line total")
                    .Bold();
            });

            column.Item().Element(ComposeDivider);

            foreach (var item in _invoice.Items
                         .OrderBy(x => x.LineNumber))
            {
                column.Item().Column(itemColumn =>
                {
                    itemColumn.Spacing(2);

                    itemColumn.Item()
                        .Text(
                            $"{item.LineNumber}. " +
                            item.ProductName)
                        .Bold();

                    if (_invoice.ShowProductCode)
                    {
                        AddText(
                            itemColumn,
                            Prefix(
                                "Code",
                                item.ProductCode));
                    }

                    if (_invoice.ShowBarcode)
                    {
                        AddText(
                            itemColumn,
                            Prefix(
                                "Barcode",
                                item.Barcode));
                    }

                    if (_invoice.ShowStoreLocation)
                    {
                        AddText(
                            itemColumn,
                            Prefix(
                                "Location",
                                item.StoreLocation));
                    }

                    itemColumn.Item().Row(row =>
                    {
                        row.RelativeItem().Text(
                            $"{item.Quantity} {item.Unit} x " +
                            Money(item.UnitSellingPrice));

                        row.ConstantItem(55)
                            .AlignRight()
                            .Text(Money(item.LineTotal))
                            .Bold();
                    });

                    if (item.DiscountAmount > 0m)
                        itemColumn.Item().Text("Discount: -" + Money(item.DiscountAmount));

                    if (_invoice.ShowVAT)
                    {
                        var rate = item.VATRate.ToString(
                            "0.####",
                            CultureInfo.InvariantCulture);

                        itemColumn.Item().Text(
                            $"VAT {rate}%: " +
                            Money(item.VATAmount));
                    }
                });

                column.Item()
                    .PaddingVertical(2)
                    .Element(ComposeDivider);
            }

            column.Item().Text(
                $"Total Qty: {_invoice.TotalQuantity}")
                .Bold();
        });
    }

    private void ComposeTotals(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            AddAmount(
                column,
                "Sub Total",
                _invoice.SubTotal);

            if (_invoice.DiscountAmount > 0m)
            {
                AddAmount(
                    column,
                    "Discount",
                    -_invoice.DiscountAmount);
            }

            AddAmount(
                column,
                "Labour Charge",
                _invoice.LabourCharge);

            AddAmount(
                column,
                "VAT Amount",
                _invoice.VATAmount);

            column.Item()
                .Element(ComposeDivider);

            AddAmount(
                column,
                "Grand Total",
                _invoice.GrandTotal,
                bold: true);

            if (_invoice.ShowPaymentDetails && !_invoice.IsCancelled)
            {
                var status = _invoice.PaymentStatus == "PartiallyPaid"
                    ? "Partially paid" : _invoice.PaymentStatus;
                column.Item().PaddingTop(3).Text(
                    (_invoice.UsesLivePaymentInformation ? "Payment: " : "Saved payment: ") + status);
                AddAmount(column, "Paid", _invoice.AmountPaid);
                AddAmount(column, "Balance due", _invoice.BalanceDue, bold: true);
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.AmountInWords))
            {
                column.Item()
                    .PaddingTop(2)
                    .Text(_invoice.AmountInWords)
                    .Bold();
            }

            if (_invoice.ShowPaymentDetails && !_invoice.IsCancelled)
            {
                var paymentMethod =
                    string.IsNullOrWhiteSpace(
                        _invoice.PaymentMethods)
                        ? "Not recorded"
                        : _invoice.PaymentMethods;

                column.Item()
                    .Text(text =>
                    {
                        text.Span("Payment Method: ")
                            .Bold();

                        text.Span(paymentMethod);
                    });
            }

            column.Item()
                .AlignCenter()
                .Text("All amounts in OMR")
                .FontSize(7);
        });
    }

    private void ComposeFooter(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            if (!string.IsNullOrWhiteSpace(
                    _invoice.TermsAndConditions))
            {
                column.Item()
                    .Text("Terms and Conditions")
                    .Bold();

                AddText(
                    column,
                    _invoice.TermsAndConditions);
            }

            AddCenteredText(
                column,
                _invoice.FooterText);
        });
    }
    
    private static void AddAmount(
        ColumnDescriptor column,
        string label,
        decimal amount,
        bool bold = false)
    {
        column.Item().Row(row =>
        {
            var labelText = row.RelativeItem()
                .Text(label);

            var amountText = row.RelativeItem()
                .AlignRight()
                .Text(Money(amount));

            if (bold)
            {
                labelText.Bold();
                amountText.Bold();
            }
        });
    }

    private static void AddText(
        ColumnDescriptor column,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            column.Item().Text(value);
        }
    }

    private static void AddCenteredText(
        ColumnDescriptor column,
        string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            column.Item()
                .AlignCenter()
                .Text(value);
        }
    }

    private static void ComposeDivider(
        IContainer container)
    {
        container
            .LineHorizontal(0.5f)
            .LineColor(Colors.Black);
    }

    private static string? Prefix(
        string label,
        string? value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : $"{label}: {value}";
    }

    private static string Money(decimal amount)
    {
        return amount.ToString(
            "0.000",
            CultureInfo.InvariantCulture);
    }
}