using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddSaleInvoiceSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SaleInvoiceSnapshots",
                schema: "dbo",
                columns: table => new
                {
                    SaleInvoiceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RevisionNumber = table.Column<int>(type: "int", nullable: false),
                    IsLegacyReconstruction = table.Column<bool>(type: "bit", nullable: false),
                    InvoiceNumber = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    SaleDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CapturedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CurrencyCode = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    CompanyName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    ArabicCompanyName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CompanyPhone1 = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CompanyPhone2 = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CompanyEmail = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CompanyCRNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CompanyVATIN = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    CompanyPOBox = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    CompanyPostalCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    CompanyAddressLine1 = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CompanyAddressLine2 = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CompanyCity = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CompanyCountry = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    CompanyLogo = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    BankName = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    BankAccountNumber = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    BankAccountHolderName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CustomerName = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CustomerMobileNumber = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CustomerEmail = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CustomerAddress = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CustomerVATIN = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    SubTotal = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    LabourCharge = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    VATAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    GrandTotal = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    AmountPaid = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    BalanceDue = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    PreviousBalance = table.Column<decimal>(type: "decimal(28,3)", precision: 28, scale: 3, nullable: false),
                    CustomerBalance = table.Column<decimal>(type: "decimal(28,3)", precision: 28, scale: 3, nullable: false),
                    PaymentMethods = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    InvoiceTitle = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    PaperSize = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    ShowCompanyLogo = table.Column<bool>(type: "bit", nullable: false),
                    ShowVAT = table.Column<bool>(type: "bit", nullable: false),
                    ShowCustomerDetails = table.Column<bool>(type: "bit", nullable: false),
                    ShowPaymentDetails = table.Column<bool>(type: "bit", nullable: false),
                    ShowStoreLocation = table.Column<bool>(type: "bit", nullable: false),
                    ShowCRNumber = table.Column<bool>(type: "bit", nullable: false),
                    ShowVATIN = table.Column<bool>(type: "bit", nullable: false),
                    ShowProductCode = table.Column<bool>(type: "bit", nullable: false),
                    ShowBarcode = table.Column<bool>(type: "bit", nullable: false),
                    ShowCashierName = table.Column<bool>(type: "bit", nullable: false),
                    ShowBankDetails = table.Column<bool>(type: "bit", nullable: false),
                    ShowAmountInWords = table.Column<bool>(type: "bit", nullable: false),
                    ShowCustomerBalance = table.Column<bool>(type: "bit", nullable: false),
                    CashierName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true),
                    TermsAndConditions = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    FooterText = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleInvoiceSnapshots", x => x.SaleInvoiceSnapshotId);
                    table.CheckConstraint("CK_SaleInvoiceSnapshots_CurrencyCode", "[CurrencyCode] = 'OMR'");
                    table.CheckConstraint("CK_SaleInvoiceSnapshots_RevisionNumber", "[RevisionNumber] >= 1");
                    table.ForeignKey(
                        name: "FK_SaleInvoiceSnapshots_Sales_SaleId",
                        column: x => x.SaleId,
                        principalTable: "Sales",
                        principalColumn: "SaleId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SaleInvoiceItemSnapshots",
                schema: "dbo",
                columns: table => new
                {
                    SaleInvoiceItemSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleInvoiceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SaleItemId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProductId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineNumber = table.Column<int>(type: "int", nullable: false),
                    ProductCode = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    Brand = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Barcode = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    StoreLocation = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    UnitSellingPrice = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    SubTotal = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    DiscountAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    TaxableAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    VATRate = table.Column<decimal>(type: "decimal(9,4)", precision: 9, scale: 4, nullable: false),
                    VATAmount = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false),
                    LineTotal = table.Column<decimal>(type: "decimal(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SaleInvoiceItemSnapshots", x => x.SaleInvoiceItemSnapshotId);
                    table.CheckConstraint("CK_SaleInvoiceItemSnapshots_LineNumber", "[LineNumber] >= 1");
                    table.CheckConstraint("CK_SaleInvoiceItemSnapshots_Quantity", "[Quantity] > 0");
                    table.CheckConstraint("CK_SaleInvoiceItemSnapshots_VATRate", "[VATRate] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_SaleInvoiceItemSnapshots_SaleInvoiceSnapshots_SaleInvoiceSnapshotId",
                        column: x => x.SaleInvoiceSnapshotId,
                        principalSchema: "dbo",
                        principalTable: "SaleInvoiceSnapshots",
                        principalColumn: "SaleInvoiceSnapshotId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "UQ_SaleInvoiceItemSnapshots_LineNumber",
                schema: "dbo",
                table: "SaleInvoiceItemSnapshots",
                columns: new[] { "SaleInvoiceSnapshotId", "LineNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_SaleInvoiceItemSnapshots_SaleItem",
                schema: "dbo",
                table: "SaleInvoiceItemSnapshots",
                columns: new[] { "SaleInvoiceSnapshotId", "SaleItemId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SaleInvoiceSnapshots_InvoiceNumber",
                schema: "dbo",
                table: "SaleInvoiceSnapshots",
                column: "InvoiceNumber");

            migrationBuilder.CreateIndex(
                name: "UQ_SaleInvoiceSnapshots_Sale_Revision",
                schema: "dbo",
                table: "SaleInvoiceSnapshots",
                columns: new[] { "SaleId", "RevisionNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SaleInvoiceItemSnapshots",
                schema: "dbo");

            migrationBuilder.DropTable(
                name: "SaleInvoiceSnapshots",
                schema: "dbo");
        }
    }
}
