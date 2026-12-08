using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Expenses;

public sealed class ExpenseRequest
{
    [Required]
    public Guid ExpenseCategoryId { get; set; }

    [Required]
    public DateTime ExpenseDate { get; set; }

    [Required]
    [StringLength(250, MinimumLength = 2)]
    public string Description { get; set; } = string.Empty;

    [Range(typeof(decimal), "0.001", "999999999999999.999")]
    public decimal Amount { get; set; }

    [Range(typeof(decimal), "0", "100")]
    public decimal VATRate { get; set; }

    [Range(typeof(decimal), "0", "999999999999999.999")]
    public decimal RecoverableVATAmount { get; set; }

    [Required]
    [StringLength(50)]
    public string PaymentMethod { get; set; } = "Cash";

    [StringLength(150)]
    public string? ReferenceNumber { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }
}