using AutoGarage.Application.Features.Invoices;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AutoGarage.Infrastructure.Documents.Invoices;

internal sealed class SaleInvoiceDocument : IDocument
{
    private readonly SaleInvoiceResponse _invoice;

    private readonly bool _isA5;

    private readonly bool _hasDiscount;

    private readonly float _fontSize;

    private readonly float _cellPadding;

    private const string BorderColor = "#444444";

    private const string HeaderColor = "#F2F2F2";

    public SaleInvoiceDocument(
        SaleInvoiceResponse invoice,
        string paperSize)
    {
        ArgumentNullException.ThrowIfNull(invoice);

        if (!InvoicePaperSizes.IsInvoiceSize(paperSize))
        {
            throw new ArgumentException(
                "Only A4 and A5 invoice sizes are supported.");
        }

        _invoice = invoice;

        _isA5 = paperSize == InvoicePaperSizes.A5;

        _hasDiscount =
            invoice.Items.Any(x => x.DiscountAmount > 0m);

        _fontSize = _isA5 ? 8f : 9f;

        _cellPadding = _isA5 ? 2.5f : 3f;
    }

    public DocumentMetadata GetMetadata()
    {
        return new DocumentMetadata
        {
            Title = $"{_invoice.InvoiceTitle} " +
                    $"{_invoice.InvoiceNumber}",

            Author = _invoice.CompanyName,

            Subject = "Sales Invoice",

            Creator = "AutoGarage"
        };
    }

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Size(_isA5
                ? PageSizes.A5
                : PageSizes.A4);

            page.Margin(_isA5 ? 16 : 22);

            page.PageColor(Colors.White);

            page.DefaultTextStyle(style => style
                .FontFamily(
                    InvoicePdfFontConfiguration.EnglishFont,
                    InvoicePdfFontConfiguration.ArabicFont)
                .FontSize(_fontSize)
                .FontColor(Colors.Black));

            page.Header()
                .Element(ComposeHeader);

            page.Content()
                .PaddingTop(4)
                .Column(column =>
                {
                    column.Spacing(4);

                    if (_invoice.IsCancelled ||
                        _invoice.Status != "Completed" ||
                        !_invoice.IsLatestRevision ||
                        _invoice.IsLegacyReconstruction)
                    {
                        column.Item()
                            .Element(ComposeStatusNotice);
                    }

                    column.Item()
                        .Element(ComposeCustomer);

                    column.Item()
                        .Element(ComposeItems);

                    column.Item()
                        .Element(ComposeFinancialSummary);

                    if (!string.IsNullOrWhiteSpace(
                            _invoice.TermsAndConditions) ||
                        !string.IsNullOrWhiteSpace(
                            _invoice.FooterText))
                    {
                        column.Item()
                            .Element(ComposeTerms);
                    }
                });

            page.Footer()
                .PaddingTop(4)
                .Element(ComposeFooter);
        });
    }

    private void ComposeHeader(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            column.Item()
                .AlignCenter()
                .Text(_invoice.InvoiceTitle)
                .FontSize(_isA5 ? 14 : 17)
                .Bold();

            column.Item()
                .Border(0.7f)
                .BorderColor(BorderColor)
                .Row(row =>
                {
                    row.RelativeItem(3)
                        .Padding(_cellPadding)
                        .Element(ComposeCompany);

                    row.RelativeItem(2)
                        .BorderLeft(0.7f)
                        .BorderColor(BorderColor)
                        .Padding(_cellPadding)
                        .Element(ComposeInvoiceInformation);
                });
        });
    }
    private void ComposeCompany(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(1.5f);

            if (_invoice.ShowCompanyLogo &&
                _invoice.CompanyLogo is { Length: > 0 })
            {
                column.Item()
                    .AlignLeft()
                    .Width(_isA5 ? 60 : 80)
                    .Height(_isA5 ? 30 : 40)
                    .Image(_invoice.CompanyLogo)
                    .FitArea();
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.ArabicCompanyName))
            {
                column.Item()
                    .ContentFromRightToLeft()
                    .AlignLeft()
                    .Text(_invoice.ArabicCompanyName)
                    .FontFamily(
                        InvoicePdfFontConfiguration.ArabicFont)
                    .FontSize(_isA5 ? 10 : 12);
            }

            column.Item()
                .Text(_invoice.CompanyName)
                .FontSize(_isA5 ? 11 : 13)
                .Bold();

            var phones =
                InvoicePdfFormatting.JoinNonEmpty(
                    " / ",
                    _invoice.CompanyPhone1,
                    _invoice.CompanyPhone2);

            if (phones != null)
            {
                column.Item()
                    .Text($"GSM: {phones}");
            }

            if (_invoice.ShowCRNumber &&
                !string.IsNullOrWhiteSpace(
                    _invoice.CompanyCRNumber))
            {
                column.Item()
                    .Text($"CR No: {_invoice.CompanyCRNumber}");
            }

            var postalDetails =
                InvoicePdfFormatting.JoinNonEmpty(
                    " | ",
                    string.IsNullOrWhiteSpace(
                        _invoice.CompanyPOBox)
                        ? null
                        : $"P.O. Box: {_invoice.CompanyPOBox}",

                    string.IsNullOrWhiteSpace(
                        _invoice.CompanyPostalCode)
                        ? null
                        : $"Postal Code: {_invoice.CompanyPostalCode}");

            if (postalDetails != null)
            {
                column.Item()
                    .Text(postalDetails);
            }

            var address =
                InvoicePdfFormatting.JoinNonEmpty(
                    ", ",
                    _invoice.CompanyAddressLine1,
                    _invoice.CompanyAddressLine2,
                    _invoice.CompanyCity,
                    _invoice.CompanyCountry);

            if (address != null)
            {
                column.Item()
                    .Text(address);
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.CompanyEmail))
            {
                column.Item()
                    .Text($"Email: {_invoice.CompanyEmail}");
            }

            if ((_invoice.ShowVATIN ||
                 _invoice.VATAmount > 0m ||
                 _invoice.Items.Any(x => x.VATRate > 0m)) &&
                !string.IsNullOrWhiteSpace(
                    _invoice.CompanyVATIN))
            {
                column.Item()
                    .Text($"VATIN: {_invoice.CompanyVATIN}")
                    .Bold();
            }
        });
    }

    private void ComposeInvoiceInformation(
        IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(4);

            column.Item()
                .Text(text =>
                {
                    text.Span("Invoice No: ").Bold();

                    text.Span(_invoice.InvoiceNumber);
                });

            column.Item()
                .Text(text =>
                {
                    text.Span("Date: ").Bold();

                    text.Span(
                        InvoicePdfFormatting.Date(
                            _invoice.SaleDate));
                });
        });
    }

    private void ComposeStatusNotice(
        IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            if (_invoice.IsCancelled)
            {
                column.Item()
                    .Border(1)
                    .BorderColor(Colors.Red.Darken2)
                    .Padding(5)
                    .AlignCenter()
                    .Text("CANCELLED - NOT AN ACTIVE INVOICE")
                    .FontColor(Colors.Red.Darken2)
                    .Bold();
            }
            else if (_invoice.Status != "Completed")
            {
                column.Item()
                    .Border(1)
                    .Padding(5)
                    .AlignCenter()
                    .Text("NOT AN ACTIVE COMPLETED INVOICE")
                    .Bold();
            }

            if (!_invoice.IsLatestRevision)
            {
                column.Item()
                    .Border(0.7f)
                    .Padding(4)
                    .AlignCenter()
                    .Text("SUPERSEDED INVOICE REVISION")
                    .Bold();
            }

            if (_invoice.IsLegacyReconstruction)
            {
                column.Item()
                    .Border(0.7f)
                    .Padding(4)
                    .Text(
                        "RECONSTRUCTED INVOICE - Original " +
                        "historical master data could not " +
                        "be verified.")
                    .FontSize(_fontSize - 1);
            }
        });
    }

    private void ComposeCustomer(IContainer container)
    {
        container
            .Border(0.7f)
            .BorderColor(BorderColor)
            .Padding(_cellPadding)
            .Column(column =>
            {
                column.Spacing(2);

                column.Item()
                    .Text(text =>
                    {
                        text.Span("Bill To: ").Bold();

                        text.Span(_invoice.CustomerName)
                            .Bold();
                    });

                if (_invoice.ShowCustomerDetails)
                {
                    if (!string.IsNullOrWhiteSpace(
                            _invoice.CustomerMobileNumber))
                    {
                        column.Item()
                            .Text(
                                $"Mobile: " +
                                $"{_invoice.CustomerMobileNumber}");
                    }

                    if (!string.IsNullOrWhiteSpace(
                            _invoice.CustomerEmail))
                    {
                        column.Item()
                            .Text(
                                $"Email: {_invoice.CustomerEmail}");
                    }
                }
            });
    }


    private void ComposeItems(IContainer container)
    {
        container.Table(table =>
        {
            table.ColumnsDefinition(columns =>
            {
                columns.RelativeColumn(0.55f); // #

                columns.RelativeColumn(3.5f);  // Item

                columns.RelativeColumn(0.65f); // Qty

                columns.RelativeColumn(0.85f); // Unit

                columns.RelativeColumn(1.4f); // Price

                if (_hasDiscount)
                {
                    columns.RelativeColumn(1.3f);
                }

                columns.RelativeColumn(0.85f); // VAT %

                columns.RelativeColumn(1.4f); // VAT amount

                columns.RelativeColumn(1.55f); // Amount
            });

            table.Header(header =>
            {
                header.Cell()
                    .Element(HeaderCell)
                    .AlignCenter()
                    .Text("#");

                header.Cell()
                    .Element(HeaderCell)
                    .Text("Item name");

                header.Cell()
                    .Element(HeaderCell)
                    .AlignCenter()
                    .Text("Qty");

                header.Cell()
                    .Element(HeaderCell)
                    .AlignCenter()
                    .Text("Unit");

                header.Cell()
                    .Element(HeaderCell)
                    .AlignRight()
                    .Text("Price/ Unit");

                if (_hasDiscount)
                {
                    header.Cell()
                        .Element(HeaderCell)
                        .AlignRight()
                        .Text("Discount");
                }

                header.Cell()
                    .Element(HeaderCell)
                    .AlignCenter()
                    .Text("VAT %");

                header.Cell()
                    .Element(HeaderCell)
                    .AlignRight()
                    .Text("VAT Amount");

                header.Cell()
                    .Element(HeaderCell)
                    .AlignRight()
                    .Text("Amount");
            });

            foreach (var item in _invoice.Items
                         .OrderBy(x => x.LineNumber))
            {
                table.Cell()
                    .Element(BodyCell)
                    .AlignCenter()
                    .Text(item.LineNumber.ToString());

                table.Cell()
                    .Element(BodyCell)
                    .Element(c => ComposeItemName(c, item));

                table.Cell()
                    .Element(BodyCell)
                    .AlignCenter()
                    .Text(
                        InvoicePdfFormatting.Quantity(
                            item.Quantity));

                table.Cell()
                    .Element(BodyCell)
                    .AlignCenter()
                    .Text(item.Unit);

                table.Cell()
                    .Element(BodyCell)
                    .AlignRight()
                    .Text(
                        InvoicePdfFormatting.Money(
                            item.UnitSellingPrice));

                if (_hasDiscount)
                {
                    table.Cell()
                        .Element(BodyCell)
                        .AlignRight()
                        .Text(
                            InvoicePdfFormatting.Money(
                                item.DiscountAmount));
                }

                table.Cell()
                    .Element(BodyCell)
                    .AlignCenter()
                    .Text(
                        InvoicePdfFormatting.Percentage(
                            item.VATRate));

                table.Cell()
                    .Element(BodyCell)
                    .AlignRight()
                    .Text(
                        InvoicePdfFormatting.Money(
                            item.VATAmount));

                table.Cell()
                    .Element(BodyCell)
                    .AlignRight()
                    .Text(
                        InvoicePdfFormatting.Money(
                            item.LineTotal));
            }


            table.Cell()
                .ColumnSpan(2)
                .Element(TotalCell)
                .Text("Total");

            table.Cell()
                .Element(TotalCell)
                .AlignCenter()
                .Text(
                    InvoicePdfFormatting.Quantity(
                        _invoice.TotalQuantity));

            table.Cell()
                .Element(TotalCell)
                .Text(string.Empty);

            table.Cell()
                .Element(TotalCell)
                .Text(string.Empty);

            if (_hasDiscount)
            {
                table.Cell()
                    .Element(TotalCell)
                    .AlignRight()
                    .Text(
                        InvoicePdfFormatting.Money(
                            _invoice.DiscountAmount));
            }

            table.Cell()
                .Element(TotalCell)
                .Text(string.Empty);

            table.Cell()
                .Element(TotalCell)
                .AlignRight()
                .Text(
                    InvoicePdfFormatting.Money(
                        _invoice.VATAmount));

            table.Cell()
                .Element(TotalCell)
                .AlignRight()
                .Text(
                    InvoicePdfFormatting.Money(
                        _invoice.Items.Sum(x => x.LineTotal)));
        });
    }

    private void ComposeItemName(
        IContainer container,
        SaleInvoiceItemResponse item)
    {
        container.Column(column =>
        {
            column.Spacing(1);

            column.Item()
                .Text(item.ProductName);

            if (_invoice.ShowProductCode &&
                !string.IsNullOrWhiteSpace(
                    item.ProductCode))
            {
                column.Item()
                    .Text($"Code: {item.ProductCode}")
                    .FontSize(_fontSize - 1);
            }

            if (_invoice.ShowBarcode &&
                !string.IsNullOrWhiteSpace(
                    item.Barcode))
            {
                column.Item()
                    .Text($"Barcode: {item.Barcode}")
                    .FontSize(_fontSize - 1);
            }

            if (_invoice.ShowStoreLocation &&
                !string.IsNullOrWhiteSpace(
                    item.StoreLocation))
            {
                column.Item()
                    .Text($"Location: {item.StoreLocation}")
                    .FontSize(_fontSize - 1);
            }
        });
    }

    private IContainer HeaderCell(IContainer container)
    {
        return container
            .Border(0.5f)
            .BorderColor(BorderColor)
            .Background(HeaderColor)
            .Padding(_cellPadding)
            .DefaultTextStyle(style => style.Bold());
    }

    private IContainer BodyCell(IContainer container)
    {
        return container
            .Border(0.5f)
            .BorderColor(BorderColor)
            .Padding(_cellPadding);
    }

    private IContainer TotalCell(IContainer container)
    {
        return container
            .Border(0.5f)
            .BorderColor(BorderColor)
            .Background(HeaderColor)
            .Padding(_cellPadding)
            .DefaultTextStyle(style => style.Bold());
    }


    private void ComposeFinancialSummary(
        IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            column.Item()
                .AlignRight()
                .Width(_isA5 ? 190 : 245)
                .Border(0.7f)
                .BorderColor(BorderColor)
                .Padding(_cellPadding)
                .Element(ComposeTotals);

            if (!string.IsNullOrWhiteSpace(
                    _invoice.AmountInWords))
            {
                column.Item()
                    .Text(_invoice.AmountInWords)
                    .Bold();
            }

            if (!_invoice.IsCancelled)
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
                .Text("All amounts in OMR")
                .FontSize(_fontSize - 1);
        });
    }

    private void ComposeTotals(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            AddTotalRow(
                column,
                "Sub Total",
                _invoice.SubTotal);

            if (_invoice.DiscountAmount > 0m)
            {
                AddTotalRow(
                    column,
                    "Discount",
                    -_invoice.DiscountAmount);
            }

            AddTotalRow(
                column,
                "Labour Charge",
                _invoice.LabourCharge);

            AddTotalRow(
                column,
                "VAT Amount",
                _invoice.VATAmount);

            column.Item()
                .LineHorizontal(0.5f)
                .LineColor(BorderColor);

            AddTotalRow(
                column,
                "Grand Total",
                _invoice.GrandTotal,
                bold: true);
        });
    }

    private static void AddTotalRow(
        ColumnDescriptor column,
        string label,
        decimal amount,
        bool bold = false)
    {
        column.Item().Row(row =>
        {
            var labelText = row.RelativeItem(1.5f)
                .Text(label);

            var amountText = row.RelativeItem()
                .AlignRight()
                .Text(InvoicePdfFormatting.Money(amount));

            if (bold)
            {
                labelText.Bold();

                amountText.Bold();
            }
        });
    }

    private void ComposeTerms(IContainer container)
    {
        container
            .Border(0.7f)
            .BorderColor(BorderColor)
            .Padding(_cellPadding)
            .Column(column =>
            {
                column.Spacing(2);

                if (!string.IsNullOrWhiteSpace(
                        _invoice.TermsAndConditions))
                {
                    column.Item()
                        .Text("Terms and Conditions")
                        .Bold();

                    column.Item()
                        .Text(_invoice.TermsAndConditions)
                        .FontSize(_fontSize - 1);
                }

                if (!string.IsNullOrWhiteSpace(
                        _invoice.FooterText))
                {
                    column.Item()
                        .Text(_invoice.FooterText)
                        .FontSize(_fontSize - 1);
                }
            });
    }

    private void ComposeFooter(IContainer container)
    {
        container.Row(row =>
        {
            row.RelativeItem()
                .Text(_invoice.InvoiceNumber)
                .FontSize(_fontSize - 1);

            row.RelativeItem()
                .AlignRight()
                .Text(text =>
                {
                    text.DefaultTextStyle(
                        style => style.FontSize(_fontSize - 1));

                    text.Span("Page ");

                    text.CurrentPageNumber();

                    text.Span(" of ");

                    text.TotalPages();
                });
        });
    }
}