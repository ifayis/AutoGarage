using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Settings.System;

public sealed class UpdateSystemSettingsRequest
{
    [Required]
    [MaxLength(20)]
    public string? DateFormat { get; set; }

    [Required]
    [MaxLength(20)]
    public string? TimeFormat { get; set; }

    [Required]
    [Range(10, 100)]
    public int? DefaultPageSize { get; set; }

    [Required]
    [MaxLength(50)]
    public string? DefaultPaymentMethod { get; set; }

    [Required]
    public bool? EnableLowStockAlerts { get; set; }

    [Required]
    public bool? EnableOutOfStockAlerts { get; set; }
}