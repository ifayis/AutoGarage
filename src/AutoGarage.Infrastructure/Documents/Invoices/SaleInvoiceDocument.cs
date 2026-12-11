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

        _fontSize = _isA5 ? 8f : 10f;

        _cellPadding = _isA5 ? 3f : 5f;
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

            page.Margin(_isA5 ? 18 : 25);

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
                .PaddingTop(5)
                .Column(column =>
                {
                    column.Spacing(5);

                    column.Item()
                        .Element(ComposeStatusNotice);

                    column.Item()
                        .Element(ComposeCustomer);

                    column.Item()
                        .Element(ComposeItems);

                    column.Item()
                        .Element(ComposeFinancialSummary);

                    if (_invoice.ShowPaymentDetails &&
                        _invoice.Payments.Count > 0)
                    {
                        column.Item()
                            .Element(ComposePayments);
                    }

                    column.Item()
                        .Element(ComposeTermsAndBankDetails);
                });

            page.Footer()
                .PaddingTop(5)
                .Element(ComposeFooter);
        });
    }


    private void ComposeHeader(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(4);

            column.Item()
                .AlignCenter()
                .Text(_invoice.InvoiceTitle)
                .FontSize(_isA5 ? 15 : 19)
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
            column.Spacing(2);

            if (_invoice.ShowCompanyLogo &&
                _invoice.CompanyLogo is { Length: > 0 })
            {
                column.Item()
                    .AlignLeft()
                    .Width(_isA5 ? 65 : 90)
                    .Height(_isA5 ? 38 : 50)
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
                    .FontSize(_isA5 ? 11 : 14);
            }

            column.Item()
                .Text(_invoice.CompanyName)
                .FontSize(_isA5 ? 12 : 15)
                .Bold();

            var phones =
                InvoicePdfFormatting.JoinNonEmpty(
                    " / ",
                    _invoice.CompanyPhone1,
                    _invoice.CompanyPhone2);

            if (phones != null)
            {
                column.Item().Text($"GSM: {phones}");
            }

            if (_invoice.ShowCRNumber &&
                !string.IsNullOrWhiteSpace(
                    _invoice.CompanyCRNumber))
            {
                column.Item().Text(
                    $"CR No: {_invoice.CompanyCRNumber}");
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.CompanyPOBox))
            {
                column.Item().Text(
                    $"P.O. Box: {_invoice.CompanyPOBox}");
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.CompanyPostalCode))
            {
                column.Item().Text(
                    $"Postal Code: " +
                    $"{_invoice.CompanyPostalCode}");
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
                column.Item().Text(address);
            }

            if (!string.IsNullOrWhiteSpace(
                    _invoice.CompanyEmail))
            {
                column.Item().Text(
                    $"Email: {_invoice.CompanyEmail}");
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
            column.Spacing(5);

            column.Item().Text("Invoice No.").Bold();

            column.Item()
                .Text(_invoice.InvoiceNumber)
                .FontSize(_isA5 ? 10 : 12);

            column.Item().Text("Invoice Date").Bold();

            column.Item().Text(
                InvoicePdfFormatting.Date(
                    _invoice.SaleDate));

            column.Item().Text("Currency: OMR");

            if (_invoice.RevisionNumber > 1 ||
                !_invoice.IsLatestRevision)
            {
                column.Item().Text(
                    $"Revision: {_invoice.RevisionNumber}");
            }

            if (_invoice.ShowCashierName &&
                !string.IsNullOrWhiteSpace(
                    _invoice.CashierName))
            {
                column.Item().Text(
                    $"Cashier: {_invoice.CashierName}");
            }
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
                    .Text("Bill To:")
                    .Bold();

                column.Item()
                    .Text(_invoice.CustomerName)
                    .Bold();

                if (_invoice.ShowCustomerDetails)
                {
                    if (!string.IsNullOrWhiteSpace(
                            _invoice.CustomerMobileNumber))
                    {
                        column.Item().Text(
                            $"Mobile: " +
                            $"{_invoice.CustomerMobileNumber}");
                    }

                    if (!string.IsNullOrWhiteSpace(
                            _invoice.CustomerEmail))
                    {
                        column.Item().Text(
                            $"Email: {_invoice.CustomerEmail}");
                    }

                    if (!string.IsNullOrWhiteSpace(
                            _invoice.CustomerAddress))
                    {
                        column.Item().Text(
                            $"Address: " +
                            $"{_invoice.CustomerAddress}");
                    }
                }

                if (!string.IsNullOrWhiteSpace(
                        _invoice.CustomerVATIN))
                {
                    column.Item().Text(
                        $"VATIN: {_invoice.CustomerVATIN}");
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

                columns.RelativeColumn(3.2f);  // Item

                columns.RelativeColumn(0.95f); // Quantity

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
                    .Text("Quantity");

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
            column.Spacing(2);

            column.Item()
                .Text(item.ProductName);

            if (_invoice.ShowProductCode &&
                !string.IsNullOrWhiteSpace(item.ProductCode))
            {
                column.Item()
                    .Text($"Code: {item.ProductCode}")
                    .FontSize(_fontSize - 1);
            }

            if (_invoice.ShowBarcode &&
                !string.IsNullOrWhiteSpace(item.Barcode))
            {
                column.Item()
                    .Text($"Barcode: {item.Barcode}")
                    .FontSize(_fontSize - 1);
            }

            if (_invoice.ShowStoreLocation &&
                !string.IsNullOrWhiteSpace(item.StoreLocation))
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
        container
            .Border(0.7f)
            .BorderColor(BorderColor)
            .Row(row =>
            {
                row.RelativeItem()
                    .Padding(_cellPadding)
                    .Column(column =>
                    {
                        column.Spacing(4);

                        if (_invoice.ShowAmountInWords)
                        {
                            column.Item()
                                .Text("Amount in words")
                                .Bold();

                            column.Item()
                                .Text(_invoice.AmountInWords);
                        }

                        column.Item()
                            .Text("All amounts are in OMR.")
                            .FontSize(_fontSize - 1);

                        if (_invoice.ShowPaymentDetails)
                        {
                            column.Item().Text(
                                $"Payment status: " +
                                $"{FormatPaymentStatus()}");

                            if (!string.IsNullOrWhiteSpace(
                                    _invoice.PaymentMethods))
                            {
                                column.Item().Text(
                                    $"Payment method: " +
                                    $"{_invoice.PaymentMethods}");
                            }
                        }
                    });

                row.RelativeItem()
                    .BorderLeft(0.7f)
                    .BorderColor(BorderColor)
                    .Padding(_cellPadding)
                    .Element(ComposeTotals);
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

            if (_invoice.LabourCharge > 0m)
            {
                AddTotalRow(
                    column,
                    "Labour Charge",
                    _invoice.LabourCharge);
            }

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

            if (_invoice.ShowPaymentDetails)
            {
                AddTotalRow(
                    column,
                    "Received",
                    _invoice.AmountPaid);

                AddTotalRow(
                    column,
                    "Invoice Balance",
                    _invoice.BalanceDue,
                    bold: true);

                if (_invoice.UsesLivePaymentInformation)
                {
                    column.Item()
                        .Text(
                            "Payments updated: " +
                            InvoicePdfFormatting.OmanDateTime(
                                _invoice.RetrievedAtUtc))
                        .FontSize(_fontSize - 1);
                }
                else
                {
                    column.Item()
                        .Text("Historical payment amounts")
                        .FontSize(_fontSize - 1);
                }
            }

            if (_invoice.ShowCustomerBalance &&
                _invoice.CustomerId.HasValue)
            {
                column.Item()
                    .LineHorizontal(0.5f)
                    .LineColor(BorderColor);

                AddTotalRow(
                    column,
                    "Previous Balance",
                    _invoice.PreviousBalance);

                AddTotalRow(
                    column,
                    "Balance incl. Previous",
                    _invoice.CustomerBalance,
                    bold: true);

                column.Item()
                    .Text(
                        "Previous balance captured with " +
                        "this invoice revision; not a live " +
                        "customer account statement.")
                    .FontSize(_fontSize - 1);
            }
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

    private string FormatPaymentStatus()
    {
        return _invoice.PaymentStatus switch
        {
            "PartiallyPaid" => "Partially Paid",

            "Paid" => "Paid",

            "Unpaid" => "Unpaid",

            _ => _invoice.PaymentStatus
        };
    }


    private void ComposePayments(IContainer container)
    {
        container.Column(column =>
        {
            column.Spacing(3);

            column.Item()
                .Text("Payment Details")
                .Bold();

            column.Item().Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.RelativeColumn(1.2f);

                    columns.RelativeColumn();

                    columns.RelativeColumn(1.5f);

                    columns.RelativeColumn();
                });

                table.Header(header =>
                {
                    header.Cell()
                        .Element(HeaderCell)
                        .Text("Date");

                    header.Cell()
                        .Element(HeaderCell)
                        .Text("Method");

                    header.Cell()
                        .Element(HeaderCell)
                        .Text("Reference");

                    header.Cell()
                        .Element(HeaderCell)
                        .AlignRight()
                        .Text("Amount");
                });

                foreach (var payment in _invoice.Payments)
                {
                    table.Cell()
                        .Element(BodyCell)
                        .Text(
                            InvoicePdfFormatting.Date(
                                payment.PaidAt));

                    table.Cell()
                        .Element(BodyCell)
                        .Text(payment.PaymentMethod);

                    table.Cell()
                        .Element(BodyCell)
                        .Text(
                            payment.PaymentReference ?? "-");

                    table.Cell()
                        .Element(BodyCell)
                        .AlignRight()
                        .Text(
                            InvoicePdfFormatting.Money(
                                payment.Amount));
                }
            });
        });
    }

    private void ComposeTermsAndBankDetails(
        IContainer container)
    {
        var hasBankDetails =
            _invoice.ShowBankDetails &&
            (
                !string.IsNullOrWhiteSpace(_invoice.BankName) ||
                !string.IsNullOrWhiteSpace(
                    _invoice.BankAccountNumber) ||
                !string.IsNullOrWhiteSpace(
                    _invoice.BankAccountHolderName)
            );

        container
            .Border(0.7f)
            .BorderColor(BorderColor)
            .Row(row =>
            {
                row.RelativeItem()
                    .Padding(_cellPadding)
                    .Column(column =>
                    {
                        column.Spacing(4);

                        if (!string.IsNullOrWhiteSpace(
                                _invoice.TermsAndConditions))
                        {
                            column.Item()
                                .Text("Terms and conditions")
                                .Bold();

                            column.Item()
                                .Text(
                                    _invoice.TermsAndConditions);
                        }

                        if (!string.IsNullOrWhiteSpace(
                                _invoice.FooterText))
                        {
                            column.Item()
                                .Text(_invoice.FooterText);
                        }
                    });

                if (hasBankDetails)
                {
                    row.RelativeItem()
                        .BorderLeft(0.7f)
                        .BorderColor(BorderColor)
                        .Padding(_cellPadding)
                        .Column(column =>
                        {
                            column.Spacing(3);

                            column.Item()
                                .Text("Company's Bank Details")
                                .Bold();

                            if (!string.IsNullOrWhiteSpace(
                                    _invoice.BankName))
                            {
                                column.Item().Text(
                                    $"Bank Name: " +
                                    $"{_invoice.BankName}");
                            }

                            if (!string.IsNullOrWhiteSpace(
                                    _invoice.BankAccountNumber))
                            {
                                column.Item().Text(
                                    $"Account No: " +
                                    $"{_invoice.BankAccountNumber}");
                            }

                            if (!string.IsNullOrWhiteSpace(
                                    _invoice.BankAccountHolderName))
                            {
                                column.Item().Text(
                                    $"Account Holder: " +
                                    $"{_invoice.BankAccountHolderName}");
                            }
                        });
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